using System.Collections.Generic;
using UnityEngine;

// Counts visual bundles. Deposits, inventory and gift dispatch never consume this budget.
internal static class HayVisualBudget
{
    internal const int StartsPerFrame = 128;
    internal const int MovingLimit = 2048;
    const int LocalStarts = 24;
    const int LocalMoving = 192;
    static readonly List<ParticleSystem> emitters = new();
    static readonly List<Flights> streams = new();
    static int frame = -1, started, moving;

    static void BeginFrame()
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        started = moving = 0;
        for (int i = emitters.Count - 1; i >= 0; --i)
        {
            var emitter = emitters[i];
            if (!emitter) emitters.RemoveAt(i);
            else moving += emitter.particleCount;
        }
        for (int i = streams.Count - 1; i >= 0; --i)
        {
            if (!streams[i].owner) streams.RemoveAt(i);
            else moving += streams[i].current.Count;
        }
    }

    static int Take(int requested, bool local, int minimum = 0)
    {
        int frameRoom = StartsPerFrame - started - (local ? 0 : LocalStarts);
        int liveRoom = MovingLimit - moving - (local ? 0 : LocalMoving);
        int count = Mathf.Max(0, Mathf.Min(requested, Mathf.Min(frameRoom, liveRoom)));
        if (count < minimum) count = Mathf.Clamp(minimum, 0, requested);
        started += count;
        moving += count;
        return count;
    }

    internal static int Reserve(ParticleSystem emitter, int requested, bool local = false, int minimum = 0)
    {
        BeginFrame();
        if (!emitters.Contains(emitter))
        {
            emitters.Add(emitter);
            moving += emitter.particleCount;
        }
        return Take(requested, local, minimum);
    }

    internal static void Emit(ParticleSystem emitter, ParticleSystem.EmitParams particle, int count, bool local = false)
    {
        int accepted = Reserve(emitter, count, local);
        if (accepted > 0) emitter.Emit(particle, accepted);
    }

    // For effects that compute trajectories themselves and replace the whole particle buffer.
    internal sealed class Flights
    {
        internal Object owner;
        internal HashSet<long> current = new();
        HashSet<long> next = new();
        int retained;

        internal void Begin(Object source)
        {
            BeginFrame();
            if (!owner)
            {
                owner = source;
                streams.Add(this);
            }
            next.Clear();
            retained = 0;
        }

        internal bool Show(int lane, int generation = 0, bool local = false)
        {
            long id = ((long)generation << 32) | (uint)lane;
            if (current.Contains(id))
            {
                if (next.Add(id)) retained++;
            }
            else
            {
                if (Take(1, local) == 0) return false;
                next.Add(id);
            }
            return true;
        }

        internal void Clear()
        {
            if (owner && current.Count > 0) { Begin(owner); End(); }
        }

        internal void End()
        {
            moving -= current.Count - retained;
            (current, next) = (next, current);
        }
    }
}
