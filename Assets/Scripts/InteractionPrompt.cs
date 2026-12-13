using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public class InteractionPrompt : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private bool yAxisOnly = true;

    [SerializeField] private float duration = 0.15f;

    private bool _visible;
    private float _progress;
    private float _baseScale = 1f;
    private Transform _target;
    private Vector3 _offset;
    private string _text;

    private void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);

        _baseScale = transform.localScale.x;
        transform.localScale = Vector3.zero;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    public void Bind(Transform target, Vector3 offset)
    {
        _target = target;
        _offset = offset;
        Follow();
    }

    public void SetText(string text)
    {
        if (label == null || _text == text) return;
        _text = text;
        label.text = text;
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
    }

    private void LateUpdate()
    {
        float step = Time.unscaledDeltaTime / Mathf.Max(0.0001f, duration);
        _progress = Mathf.MoveTowards(_progress, _visible ? 1f : 0f, step);
        transform.localScale = Vector3.one * (_baseScale * _progress);
        Follow();
    }

    private void Follow()
    {
        if (_target != null) transform.position = _target.position + _offset;

        Camera cam = Camera.main;
        if (cam == null) return;

        Quaternion rot = cam.transform.rotation;
        if (yAxisOnly) rot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
        transform.rotation = rot;
    }
}
