using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.CPU;
using ILGPU.Runtime.Cuda;
using System;
using System.Drawing;

namespace DeepBridgeWindowsApp.CUDA
{
    public class CudaDicomProcessor : IDisposable
    {
        private Context context;
        private Accelerator accelerator;

        private Action<Index1D, ArrayView<byte>, ArrayView<byte>,
            int, int, int, int, int, double, double> pixelKernel;

        public CudaDicomProcessor()
        {
            context = Context.Create(builder => builder.Cuda().CPU().EnableAlgorithms());

            var availableDevices = context.Devices;
            Console.WriteLine("Available Accelerators:");
            foreach (var deviceInfo in availableDevices)
            {
                Console.WriteLine($"- {deviceInfo.Name} ({deviceInfo.AcceleratorType})");
            }

            var selectedDevice = context.GetPreferredDevice(preferCPU: false);
            accelerator = selectedDevice.CreateAccelerator(context);

            Console.WriteLine($"\nUsing accelerator: {accelerator.Name}");
            Console.WriteLine($"Accelerator Type: {accelerator.AcceleratorType}");

            pixelKernel = accelerator.LoadAutoGroupedStreamKernel<Index1D, ArrayView<byte>,
                ArrayView<byte>, int, int, int, int, int, double, double>(ProcessPixelKernel);
        }

        private static void ProcessPixelKernel(
            Index1D index,
            ArrayView<byte> inputData,
            ArrayView<byte> outputData,
            int windowCenter,
            int windowWidth,
            int bitsStored,
            int pixelRepresentation,
            int bitsAllocated,
            double rescaleSlope,
            double rescaleIntercept)
        {
            var i = index * 2;
            if (i >= inputData.Length - 1) return;

            ushort storedValue = (ushort)((inputData[i]) | (inputData[i + 1] << 8));

            var mask = (ushort)(ushort.MaxValue >> (bitsAllocated - bitsStored));
            var maskedValue = storedValue & mask;
            var maxValue = 1 << bitsStored;

            double pixelValue = maskedValue;
            if (pixelRepresentation == 1 && pixelValue > (maxValue / 2))
            {
                pixelValue = pixelValue - maxValue;
            }

            double realValue = (pixelValue * rescaleSlope) + rescaleIntercept;

            double windowHalf = ((windowWidth - 1) / 2.0) - 0.5;
            byte intensity;
            byte alpha;

            if (realValue <= windowCenter - windowHalf)
            {
                intensity = 0;
                alpha = 0;
            }
            else if (realValue >= windowCenter + windowHalf)
            {
                intensity = 255;
                alpha = 255;
            }
            else
            {
                double normalized = (realValue - (windowCenter - windowHalf)) / windowWidth;
                intensity = (byte)(normalized * 255);
                alpha = 255;
            }

            var outIndex = (index * 4);
            outputData[outIndex] = intensity;
            outputData[outIndex + 1] = intensity;
            outputData[outIndex + 2] = intensity;
            outputData[outIndex + 3] = alpha;
        }

        public byte[] ProcessPixelData(
            byte[] inputData,
            int windowCenter,
            int windowWidth,
            int bitsStored,
            int pixelRepresentation,
            int bitsAllocated,
            double rescaleSlope,
            double rescaleIntercept)
        {
            var outputLength = (inputData.Length / 2) * 4;
            var output = new byte[outputLength];

            using (var deviceInput = accelerator.Allocate1D(inputData))
            using (var deviceOutput = accelerator.Allocate1D<byte>(outputLength))
            {
                deviceInput.CopyFromCPU(inputData);

                var numElements = inputData.Length / 2;
                pixelKernel(numElements, deviceInput.View, deviceOutput.View,
                    windowCenter, windowWidth, bitsStored, pixelRepresentation,
                    bitsAllocated, rescaleSlope, rescaleIntercept);

                deviceOutput.CopyToCPU(output);
            }

            return output;
        }

        public void Dispose()
        {
            accelerator?.Dispose();
            context?.Dispose();
        }
    }
}
