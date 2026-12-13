using UnityEngine;

public class CameraOcclusionFader : MonoBehaviour
{
    public static bool Suppressed;

    public Transform target;
    public float targetHeight = 1f;
    public float holeRadius = 1.8f;
    public float horizontalScale = 1.8f;
    public float playerMargin = 0.8f;
    public float minWorldHeightOffset = 0.15f;

    private static readonly int HolePosId = Shader.PropertyToID("_OcclusionHolePos");
    private static readonly int HoleParamsId = Shader.PropertyToID("_OcclusionHoleParams");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttach()
    {
        Camera main = Camera.main;
        if (main != null && main.GetComponent<CameraOcclusionFader>() == null)
            main.gameObject.AddComponent<CameraOcclusionFader>();
    }

    private void OnDisable()
    {
        Shader.SetGlobalVector(HolePosId, Vector4.zero);
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            PlayerManager p = PlayerManager.Instance;
            if (p == null) return;
            target = p.transform;
        }

        Vector3 pos = target.position + Vector3.up * targetHeight;
        Shader.SetGlobalVector(HolePosId, new Vector4(pos.x, pos.y, pos.z, Suppressed ? 0f : holeRadius));
        Shader.SetGlobalVector(HoleParamsId, new Vector4(playerMargin, target.position.y + minWorldHeightOffset, horizontalScale, 0f));
    }
}
