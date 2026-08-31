using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.Cuda;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DeepBridgeWindowsApp.CUDA
{
    public class CudaBatchProcessor : IDisposable
    {
        private const int BATCH_SIZE = 100;
        private const long MAX_GPU_MEMORY = 4L * 1024 * 1024 * 1024;
        private readonly Context context;

        public Accelerator Accelerator { get; private set; }

        private readonly Dictionary<string, MemoryBuffer1D<byte, Stride1D.Dense>> persistentInputBuffers = new Dictionary<string, MemoryBuffer1D<byte, Stride1D.Dense>>();
        
        private MemoryBuffer1D<byte, Stride1D.Dense> sharedOutputBuffer;

        private readonly Action<Index1D, ArrayView<byte>, ArrayView<byte>, int, int, int, int, int, double, double> pixelKernel;

        public CudaBatchProcessor()
        {
            context = Context.Create(builder => builder.Cuda());

            var device = context.Devices.First(d => d.AcceleratorType == AcceleratorType.Cuda);
            Accelerator = device.CreateAccelerator(context);

            Console.WriteLine($"Using GPU: {Accelerator.Name}");
            Console.WriteLine($"Available Memory: {Accelerator.MemorySize / (1024 * 1024 * 1024)}GB");

            pixelKernel = Accelerator.LoadAutoGroupedStreamKernel<Index1D, ArrayView<byte>,
                ArrayView<byte>, int, int, int, int, int, double, double>(ProcessPixelKernel);
        }

        public void LoadDicomSliceToGPU(string sliceId, byte[] inputData)
        {
            if (persistentInputBuffers.ContainsKey(sliceId))
            {
                return;
            }

            var deviceBuffer = Accelerator.Allocate1D<byte>(inputData);
            deviceBuffer.CopyFromCPU(inputData);
            
            persistentInputBuffers[sliceId] = deviceBuffer;
            
            Console.WriteLine($"Loaded slice {sliceId} to GPU memory");
        }
        
        public void UnloadDicomSliceFromGPU(string sliceId)
        {
            if (persistentInputBuffers.TryGetValue(sliceId, out var buffer))
            {
                buffer.Dispose();
                persistentInputBuffers.Remove(sliceId);
                Console.WriteLine($"Unloaded slice {sliceId} from GPU memory");
            }
        }

        public byte[] ProcessSlice(
            string sliceId,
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
            
            MemoryBuffer1D<byte, Stride1D.Dense> deviceInput;
            bool usingPersistentBuffer = persistentInputBuffers.TryGetValue(sliceId, out deviceInput);
            
            try
            {
                if (!usingPersistentBuffer)
                {
                    deviceInput = Accelerator.Allocate1D(inputData);
                    deviceInput.CopyFromCPU(inputData);
                }
                
                if (sharedOutputBuffer == null || sharedOutputBuffer.Length < outputLength)
                {
                    sharedOutputBuffer?.Dispose();
                    sharedOutputBuffer = Accelerator.Allocate1D<byte>(outputLength);
                }

                var numElements = inputData.Length / 2;

                pixelKernel(new Index1D((int)numElements), deviceInput.View, sharedOutputBuffer.View,
                    windowCenter, windowWidth, bitsStored,
                    pixelRepresentation, bitsAllocated,
                    rescaleSlope, rescaleIntercept);

                Accelerator.Synchronize();
                
                sharedOutputBuffer.CopyToCPU(output);
            }
            finally
            {
                if (!usingPersistentBuffer)
                {
                    deviceInput?.Dispose();
                }
            }
            
            return output;
        }
        
        public void PreloadBatch(Dictionary<string, byte[]> slices)
        {
            CleanupUnusedBuffers();
            
            foreach (var slice in slices)
            {
                LoadDicomSliceToGPU(slice.Key, slice.Value);
            }
        }
        
        public void CleanupUnusedBuffers(IEnumerable<string> activeSliceIds = null)
        {
            if (activeSliceIds == null)
            {
                return;
            }
            
            var activeSet = new HashSet<string>(activeSliceIds);
            var keysToRemove = persistentInputBuffers.Keys.Where(k => !activeSet.Contains(k)).ToList();
            
            foreach (var key in keysToRemove)
            {
                UnloadDicomSliceFromGPU(key);
            }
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
            foreach (var buffer in persistentInputBuffers.Values)
            {
                buffer.Dispose();
            }
            persistentInputBuffers.Clear();
            
            sharedOutputBuffer?.Dispose();
            
            Accelerator?.Dispose();
            context?.Dispose();
        }
    }
}
