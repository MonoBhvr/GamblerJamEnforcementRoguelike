using System;

public struct EntityHandle : IEquatable<EntityHandle>
{
    public int id;
    public uint version;

    public bool Equals(EntityHandle other) => id == other.id && version == other.version;
    public override bool Equals(object obj) => obj is EntityHandle other && Equals(other);
    public override int GetHashCode() => unchecked(id * 397 ^ (int)version);
}

internal struct SparseSlot
{
    public int denseIndex;
    public uint version;
}
