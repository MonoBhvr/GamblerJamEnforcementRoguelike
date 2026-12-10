using System.Collections.Generic;
using UnityEngine;

public abstract class Interaction : MonoBehaviour
{
    public static KeyCode InteractKey = KeyCode.F;

    private static readonly List<Interaction> Active = new List<Interaction>();

    [SerializeField] protected float interactRadius = 2f;

    public bool InRange { get; private set; }
    public bool IsNearest { get; private set; }

    protected virtual bool CanInteract => true;

    protected abstract void Interact();

    protected virtual void OnEnter() { }
    protected virtual void OnExit() { }

    protected virtual void OnEnable()
    {
        Active.Add(this);
    }

    protected virtual void OnDisable()
    {
        Active.Remove(this);
        if (InRange)
        {
            InRange = false;
            IsNearest = false;
            OnExit();
        }
    }

    protected virtual void Update()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null) return;

        float sqr = (player.transform.position - transform.position).sqrMagnitude;
        bool inRange = CanInteract && sqr <= interactRadius * interactRadius;

        if (inRange != InRange)
        {
            InRange = inRange;
            if (inRange) OnEnter(); else OnExit();
        }

        IsNearest = inRange && IsClosest(player.transform.position, sqr);

        if (IsNearest && Input.GetKeyDown(InteractKey))
            Interact();
    }

    private bool IsClosest(Vector3 playerPos, float mySqr)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            Interaction other = Active[i];
            if (other == this || !other.CanInteract) continue;

            float otherSqr = (playerPos - other.transform.position).sqrMagnitude;
            if (otherSqr > other.interactRadius * other.interactRadius) continue;
            if (otherSqr < mySqr || (otherSqr == mySqr && other.GetInstanceID() < GetInstanceID()))
                return false;
        }
        return true;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
