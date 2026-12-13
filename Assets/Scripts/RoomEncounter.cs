using UnityEngine;

public class RoomEncounter : MonoBehaviour
{
    private enum Phase
    {
        Waiting,
        Locked,
        Cleared
    }

    [SerializeField] private Vector2 size = new Vector2(22f, 22f);
    [SerializeField] private float triggerInset = 3f;
    [SerializeField] private float clearDelay = 0.6f;
    [SerializeField] private RoomGate[] gates;

    private Phase _phase;
    private float _emptySince = -1f;

    public bool IsCleared => _phase == Phase.Cleared;
    public bool IsLocked => _phase == Phase.Locked;

    private void Update()
    {
        if (_phase == Phase.Cleared)
            return;

        GameManager gm = GameManager.Instance;
        PlayerManager player = PlayerManager.Instance;
        if (gm == null || player == null || gm.enemySimulation == null || !gm.enemySimulation.initialPlacementDone)
            return;

        if (_phase == Phase.Waiting)
        {
            if (!player.isDead && Contains(player.transform.position, triggerInset))
                Lock();
            return;
        }

        float radius = size.magnitude * 0.5f + 2f;
        bool anyEnemy = gm.enemySimulation.TryFindNearestEnemy(transform.position, radius, out _);
        if (anyEnemy)
        {
            _emptySince = -1f;
            return;
        }

        if (_emptySince < 0f)
            _emptySince = Time.time;
        if (Time.time - _emptySince >= clearDelay)
            Unlock();
    }

    private bool Contains(Vector3 point, float inset)
    {
        Vector3 local = point - transform.position;
        return Mathf.Abs(local.x) <= size.x * 0.5f - inset && Mathf.Abs(local.z) <= size.y * 0.5f - inset;
    }

    private void Lock()
    {
        _phase = Phase.Locked;
        _emptySince = -1f;
        SetGates(true);
    }

    private void Unlock()
    {
        _phase = Phase.Cleared;
        SetGates(false);
    }

    private void SetGates(bool closed)
    {
        if (gates == null)
            return;
        foreach (RoomGate gate in gates)
            if (gate != null)
                gate.SetClosed(closed);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 1f, size.y));
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x - triggerInset * 2f, 1f, size.y - triggerInset * 2f));
    }
}
