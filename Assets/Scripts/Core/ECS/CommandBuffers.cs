using System;
using Unity.Collections;

internal struct SpawnCommand
{
    public EnemySpawn spawn;
    public int request;
}

internal struct DamageCommand
{
    public EntityHandle target;
    public float damage;
}

internal sealed class CommandBuffers : IDisposable
{
    public NativeQueue<SpawnCommand> spawns = new(Allocator.Persistent);
    public NativeQueue<EntityHandle> despawns = new(Allocator.Persistent);
    public NativeQueue<DamageCommand> damage = new(Allocator.Persistent);

    public void Dispose()
    {
        spawns.Dispose();
        despawns.Dispose();
        damage.Dispose();
    }
}
