using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.Cuda;
using System;
using System.Linq;

namespace DeepBridgeWindowsApp.CUDA
{
    public class CudaProcessor : IDisposable
    {
        private readonly Context context;
        public Accelerator Accelerator { get; private set; }

        private readonly Action<Index1D,
            ArrayView<byte>,
            ArrayView<byte>,
            int, int, int, int, int,
            double, double> pixelKernel;

        public CudaProcessor()
        {
            try
            {
                context = Context.Create(builder => builder.Cuda());

                var cudaDevice = context.Devices
                    .FirstOrDefault(d => d.AcceleratorType == AcceleratorType.Cuda);

                if (cudaDevice == null)
                {
                    throw new InvalidOperationException("Aucun GPU CUDA trouvé.");
                }

                Accelerator = cudaDevice.CreateAccelerator(context);
                Console.WriteLine($"Utilisation du GPU: {Accelerator.Name}");
                Console.WriteLine($"Mémoire disponible: {Accelerator.MemorySize / (1024 * 1024 * 1024)}GB");

                pixelKernel = Accelerator.LoadAutoGroupedStreamKernel<Index1D,
                    ArrayView<byte>,
                    ArrayView<byte>,
                    int, int, int, int, int,
                    double, double>(ProcessPixelKernel);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur d'initialisation CUDA: {ex.Message}");
                throw;
            }
        }

        public unsafe void ProcessImage(
            byte[] inputData,
            byte[] outputData,
            int windowCenter,
            int windowWidth,
            int bitsStored,
            int pixelRepresentation,
            int bitsAllocated,
            double rescaleSlope,
            double rescaleIntercept)
        {
            using var deviceInput = Accelerator.Allocate1D<byte>(inputData);
            using var deviceOutput = Accelerator.Allocate1D<byte>(outputData.Length);

            deviceInput.CopyFromCPU(inputData);

            var numElements = inputData.Length / 2;
            pixelKernel(numElements,
                deviceInput.View,
                deviceOutput.View,
                windowCenter, windowWidth,
                bitsStored, pixelRepresentation, bitsAllocated,
                rescaleSlope, rescaleIntercept);

            Accelerator.Synchronize();
            deviceOutput.CopyToCPU(outputData);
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

        public void Dispose()
        {
            Accelerator?.Dispose();
            context?.Dispose();
        }
    }
}
