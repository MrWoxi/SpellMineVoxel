using System;
using System.Threading;
using UnityEngine;

// Mesh generation and destruction share the worker pool. Object and mesh writes
// share a separate budget on the main thread.
internal static class ChunkWork
{
    internal static readonly int WorkerCount = Math.Clamp(Environment.ProcessorCount - 1, 1, 4);
    internal static readonly SemaphoreSlim Workers = new(WorkerCount);

    const int ChunkOperationsPerFrame = 8;
    const double ChunkWorkSecondsPerFrame = .003;

    static int workFrame = -1;
    static int workCount;
    static double workStart;

    internal static bool TryStartMainThreadWork()
    {
        int frame = Time.frameCount;
        double now = Time.realtimeSinceStartupAsDouble;
        if (workFrame != frame)
        {
            workFrame = frame;
            workCount = 0;
            workStart = now;
        }

        if (workCount >= ChunkOperationsPerFrame ||
            (workCount > 0 && now - workStart >= ChunkWorkSecondsPerFrame)) return false;
        workCount++;
        return true;
    }
}
