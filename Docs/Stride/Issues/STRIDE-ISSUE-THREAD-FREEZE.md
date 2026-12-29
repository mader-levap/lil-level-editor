# Draft: Stride issue for freezes while render nodes are created

Ready to paste into https://github.com/stride3d/stride/issues/new?template=bug_report.yml. The headings below are the fields of that
form. Background, our measurements and our workaround: [STRIDE-RENDERING.md](../STRIDE-RENDERING.md), section 12.

Before posting, search the issues once more (searched 2026-12-29 for "GetOrCreateObjectNode" in stride3d/stride: only #3599 and pull
request #3600, about another busy-wait, in `Dispatcher.ForBatched`).

---

## Title

Rendering freezes for up to 7 seconds: busy-wait in `RootRenderFeature.GetOrCreateObjectNode` starves the main thread

## Stride version

4.4.4 (the code is unchanged on master, checked 2026-12-29)

## Platforms

Windows

## Graphics API

Direct3D 12 (the code doesn't depend on it)

## What happens

While the camera moves through a scene with several shadow maps, single frames take about 40 ms instead of 8 ms, and now and then one takes 1 to 7 seconds. It happens at random, and much more often while other programs use the CPU.

**Expected:** other programs may make frames a little longer, but never by seconds.

**Cause:** `RenderSystem.Extract` creates object nodes for all views in parallel. When two threads need the node of the same object, one creates it and the other waits in an empty loop:

https://github.com/stride3d/stride/blob/ade8ab9f51ce4c9ca7342493fe636a21fc6f7e1d/sources/engine/Stride.Rendering/Rendering/RootRenderFeature.cs#L142-L161

```csharp
else if (oldValue == -2) // Wait until whoever is inside the scope above finishes
{
    while (Volatile.Read(ref renderObject.ObjectNode.Index) == -2)
    {
    }
}
```

The workers of `Stride.Core.Threading.ThreadPool` have `ThreadPriority.Highest`, and there is one for each logical processor but one. The main thread takes part in the same work with normal priority. If it is interrupted between setting -2 and writing the index, the workers that need this object spin and never give up their processors. The main thread needs one of the few that are left. If other threads use those, it can't go on until Windows raises the priority of the starving thread, which takes seconds.

Stride's profiler shows it: in a frame of 5131 ms, the main thread and 12 of the 15 workers were in `RootRenderFeature.GetOrCreateObjectNode` for more than 5 seconds at the same time. There was no garbage collection and no shader compilation in these frames.

## Steps to reproduce

1. Computer with 16 logical processors, Windows 10, .NET 10. Scene of about 1100 pieces (590,000 triangles drawn) with a directional light and ten point lights.
2. Run three programs that each keep one processor busy.
3. Move the camera around without a frame rate limit and record the longest frame.

To confirm the cause, I changed only thread settings in the running program. Each flight took 10 to 12 s:

| Setup | Flights | Flights with a freeze over 250 ms | Longest frame |
|---|---|---|---|
| Defaults | 25 | 12 | 6986 ms |
| Main thread raised to `ThreadPriority.Highest` | 4 | 0 | 43 ms |
| Workers lowered to normal | 2 | 0 | 42 ms |
| `Dispatcher.MaxDegreeOfParallelism = 8` | 5 | 1 | 666 ms |
| Main thread raised and 8 threads | 5 | 0 | 18 ms |

I have no small project that reproduces it.

## Suggested fix

Not tested in Stride itself: wait with `SpinWait`, which gives up the processor after a few rounds, also to threads of lower priority:

```csharp
var wait = new SpinWait();
while (Volatile.Read(ref renderObject.ObjectNode.Index) == -2)
    wait.SpinOnce();
```

Other empty loops that wait for a thread of the pool may need the same (see #3599 for `Dispatcher.ForBatched`).

## Additional context

Workaround in a game: set `Thread.CurrentThread.Priority = ThreadPriority.Highest` on the main thread and lower `Dispatcher.MaxDegreeOfParallelism` at startup.
