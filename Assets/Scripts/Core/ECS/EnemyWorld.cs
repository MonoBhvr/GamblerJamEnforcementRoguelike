using System;
#if UNITY_EDITOR
using System.Runtime.CompilerServices;
#endif
using Unity.Collections;
using Unity.Mathematics;

#if UNITY_EDITOR
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

[Flags]
public enum EnemyFlags : byte
{
    Visible = 1,
    HitFlash = 2,
    Tint = 4
}

public struct EnemySpawn
{
    public float3 position;
    public float2 facingDir;
    public float radius;
    public ushort layerId;
    public ushort archetypeId;
    public ushort clipIndex;
    public float animSpeed;
    public float scale;
    public EnemyFlags flags;
    public float hp;
    public float moveSpeed;
}

internal sealed class EnemyWorld : IDisposable
{
    public NativeList<int> denseToSparse;
    public NativeList<float3> positions;
    public NativeList<int> cellKeys;
    public NativeList<float2> velocities;
    public NativeList<float2> facingDirs;
    public NativeList<float> radii;
    public NativeList<int> currentTriIndices;
    public NativeList<ushort> layerIds;
    public NativeList<EnemyLayerJump> layerJumps;
    public NativeList<ushort> archetypeIds;
    public NativeList<ushort> clipIndices;
    public NativeList<float> stateStartTimes;
    public NativeList<float> animSpeeds;
    public NativeList<float> scales;
    public NativeList<byte> flags;
    public NativeList<float> hp;
    public NativeList<float> moveSpeeds;
    public NativeList<byte> aggro;

    private NativeList<SparseSlot> _slots;
    private NativeList<int> _free;
    private readonly int _capacity;

    public int count => positions.Length;

    public EnemyWorld(int capacity)
    {
        _capacity = capacity;
        denseToSparse = Create<int>(capacity);
        positions = Create<float3>(capacity);
        cellKeys = Create<int>(capacity);
        velocities = Create<float2>(capacity);
        facingDirs = Create<float2>(capacity);
        radii = Create<float>(capacity);
        currentTriIndices = Create<int>(capacity);
        layerIds = Create<ushort>(capacity);
        layerJumps = Create<EnemyLayerJump>(capacity);
        archetypeIds = Create<ushort>(capacity);
        clipIndices = Create<ushort>(capacity);
        stateStartTimes = Create<float>(capacity);
        animSpeeds = Create<float>(capacity);
        scales = Create<float>(capacity);
        flags = Create<byte>(capacity);
        hp = Create<float>(capacity);
        moveSpeeds = Create<float>(capacity);
        aggro = Create<byte>(capacity);
        _slots = Create<SparseSlot>(capacity);
        _free = Create<int>(capacity);
    }

    private static NativeList<T> Create<T>(int capacity) where T : unmanaged => new(capacity, Allocator.Persistent);

    public EntityHandle Spawn(EnemySpawn spawn, float time)
    {
        if (count == _capacity)
            return default;

        int id = _slots.Length;
        var slot = new SparseSlot { denseIndex = count, version = 1 };
        if (_free.Length > 0)
        {
            id = _free[_free.Length - 1];
            _free.RemoveAt(_free.Length - 1);
            slot.version = _slots[id].version;
            _slots[id] = slot;
        }
        else
            _slots.Add(slot);

        denseToSparse.Add(id);
        positions.Add(spawn.position);
        cellKeys.Add(-1);
        velocities.Add(float2.zero);
        facingDirs.Add(math.normalizesafe(spawn.facingDir, new float2(0f, -1f)));
        radii.Add(math.max(0f, spawn.radius));
        currentTriIndices.Add(-1);
        layerIds.Add(spawn.layerId);
        layerJumps.Add(default);
        archetypeIds.Add(spawn.archetypeId);
        clipIndices.Add(spawn.clipIndex);
        stateStartTimes.Add(time);
        animSpeeds.Add(spawn.animSpeed);
        scales.Add(spawn.scale);
        flags.Add((byte)spawn.flags);
        hp.Add(spawn.hp);
        moveSpeeds.Add(spawn.moveSpeed);
        aggro.Add(0);
        return new EntityHandle { id = id, version = slot.version };
    }

    public bool TryResolve(EntityHandle handle, out int index)
    {
        index = -1;
        if (handle.version == 0 || (uint)handle.id >= (uint)_slots.Length)
            return false;
        var slot = _slots[handle.id];
        if (slot.version != handle.version || slot.denseIndex < 0)
            return false;
        index = slot.denseIndex;
        return true;
    }

    public EntityHandle GetHandle(int index)
    {
        int id = denseToSparse[index];
        return new EntityHandle { id = id, version = _slots[id].version };
    }

    public void Despawn(EntityHandle handle)
    {
        if (!TryResolve(handle, out int index))
            return;

        int last = count - 1;
        if (index != last)
        {
            int movedId = denseToSparse[last];
            var moved = _slots[movedId];
            moved.denseIndex = index;
            _slots[movedId] = moved;
        }

        uint version = unchecked(handle.version + 1);
        _slots[handle.id] = new SparseSlot { denseIndex = -1, version = version };
        if (version != 0)
            _free.Add(handle.id);
        denseToSparse.RemoveAtSwapBack(index);
        positions.RemoveAtSwapBack(index);
        cellKeys.RemoveAtSwapBack(index);
        velocities.RemoveAtSwapBack(index);
        facingDirs.RemoveAtSwapBack(index);
        radii.RemoveAtSwapBack(index);
        currentTriIndices.RemoveAtSwapBack(index);
        layerIds.RemoveAtSwapBack(index);
        layerJumps.RemoveAtSwapBack(index);
        archetypeIds.RemoveAtSwapBack(index);
        clipIndices.RemoveAtSwapBack(index);
        stateStartTimes.RemoveAtSwapBack(index);
        animSpeeds.RemoveAtSwapBack(index);
        scales.RemoveAtSwapBack(index);
        flags.RemoveAtSwapBack(index);
        hp.RemoveAtSwapBack(index);
        moveSpeeds.RemoveAtSwapBack(index);
        aggro.RemoveAtSwapBack(index);
    }

    public void Dispose()
    {
        denseToSparse.Dispose();
        positions.Dispose();
        cellKeys.Dispose();
        velocities.Dispose();
        facingDirs.Dispose();
        radii.Dispose();
        currentTriIndices.Dispose();
        layerIds.Dispose();
        layerJumps.Dispose();
        archetypeIds.Dispose();
        clipIndices.Dispose();
        stateStartTimes.Dispose();
        animSpeeds.Dispose();
        scales.Dispose();
        flags.Dispose();
        hp.Dispose();
        moveSpeeds.Dispose();
        aggro.Dispose();
        _slots.Dispose();
        _free.Dispose();
    }
}
