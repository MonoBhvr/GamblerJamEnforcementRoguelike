using System.Collections.Generic;
using UnityEngine;

public abstract class Interaction : MonoBehaviour
{
    public static KeyCode InteractKey = KeyCode.F;

    private static readonly List<Interaction> Active = new List<Interaction>();

    [SerializeField] protected float interactRadius = 2f;

    public bool InRange { get; private set; }
    public bool IsNearest { get; private set; }

    [SerializeField] protected Vector3 promptOffset = new Vector3(0f, 1.5f, 0f);

    [SerializeField] private GameObject promptPrefab;

    private InteractionPrompt _prompt;

    protected virtual bool CanInteract => true;

    protected virtual string PromptText => "[" + InteractKey + "]";

    protected abstract void Interact();

    protected virtual void OnEnter() { }
    protected virtual void OnExit() { }

    private InteractionPrompt EnsurePrompt()
    {
        if (_prompt != null) return _prompt;

        GameManager gm = GameManager.Instance;
        GameObject prefab = gm != null && gm.interactionPromptPrefab != null ? gm.interactionPromptPrefab : promptPrefab;
        if (prefab == null) return null;

        GameObject go = Instantiate(prefab);
        _prompt = go.GetComponent<InteractionPrompt>();
        if (_prompt == null) _prompt = go.AddComponent<InteractionPrompt>();
        _prompt.Bind(transform, promptOffset);
        return _prompt;
    }

    private void UpdatePrompt()
    {
        if (!IsNearest)
        {
            if (_prompt != null) _prompt.SetVisible(false);
            return;
        }

        InteractionPrompt prompt = EnsurePrompt();
        if (prompt == null) return;
        prompt.SetText(PromptText);
        prompt.SetVisible(true);
    }

    protected virtual void OnEnable()
    {
        Active.Add(this);
    }

    protected virtual void OnDisable()
    {
        Active.Remove(this);
        if (_prompt != null)
        {
            Destroy(_prompt.gameObject);
            _prompt = null;
        }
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
        bool inRange = CanInteract && !player.controlLocked && sqr <= interactRadius * interactRadius;

        if (inRange != InRange)
        {
            InRange = inRange;
            if (inRange) OnEnter(); else OnExit();
        }

        IsNearest = inRange && IsClosest(player.transform.position, sqr);
        UpdatePrompt();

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
