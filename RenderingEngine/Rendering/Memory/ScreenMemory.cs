using System.Numerics;
using Tooling;

namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// the frame buffer and the tables that depend only on the size of the screen. The strips of a frame share one:
/// the tables are not written after construction, and each strip draws its own columns of the buffer.
/// AI Assisted
/// </summary>
internal sealed unsafe class ScreenMemory : IDisposable
{
    private readonly AlignedMemoryPool _bufferPool;
    private readonly AlignedMemoryPool _rowDistancePool;
    private readonly AlignedMemoryPool _columnAnglePool;

    public ScreenMemory(int width, int height)
    {
        Width = width;
        Height = height;
        // a row more than is shown, so that there is room past the end of the last one
        _bufferPool = AlignedMemoryPool.GeneratePool(width * (height + 1), 1);
        _columnAnglePool = AlignedMemoryPool.GeneratePool(width, 1);
        // the floor renderers load a vector of rows at a time, so there is room to read past the last one
        _rowDistancePool = AlignedMemoryPool.GeneratePool(height + Vector<float>.Count, 1);

        GenerateColumnAngles();
        GenerateRowDistances();
    }

    public int Width { get; }

    public int Height { get; }

    public void* Buffer => _bufferPool.GetBucketPtr(0);

    /// <summary>the angle of each screen column from the view direction</summary>
    public float* ColumnAngles => _columnAnglePool.GetBucketPtr<float>(0);

    /// <summary>distance factor of each screen row, and of the bottom edge</summary>
    public float* RowDistances => _rowDistancePool.GetBucketPtr<float>(0);

    // for the skybox
    private void GenerateColumnAngles()
    {
        float* columnAngles = ColumnAngles;

        float cameraWidthIncr = 2.0f / Width;
        float cameraRay = -EngineConstants.CameraPlaneX;

        for (int x = 0; x < Width; x++, cameraRay += cameraWidthIncr)
        {
            columnAngles[x] = MathF.Atan(cameraRay);
        }
    }

    // for floors and ceilings
    private void GenerateRowDistances()
    {
        float* rowDistances = RowDistances;
        int halfHeight = Height / 2;

        // rows are ranges with an exclusive end, so the bottom of the screen is looked up too
        for (int y = 0; y <= Height; y++)
        {
            int lower = halfHeight - y;
            if (lower == 0)
            {
                lower = 1;
            }

            rowDistances[y] = Height / (float)lower;
        }
    }

    public void Dispose()
    {
        _bufferPool.Dispose();
        _rowDistancePool.Dispose();
        _columnAnglePool.Dispose();
    }
}
