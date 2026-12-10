using UnityEngine;

public class PlayerCameraController : MonoBehaviour
{
    public Transform target;
    public Camera cam;
    public float followSmoothTime = 0.18f;
    public float lookAheadDistance = 2.5f;
    public float lookAheadSmoothTime = 0.25f;
    public float dashLookAhead = 4f;
    public float dashFovKick = 8f;
    public float fovReturnSpeed = 6f;
    public float airborneZoom = 1.5f;
    public float shakeDecay = 8f;
    public float dashStartShake = 0.15f;
    public float dodgeShake = 0.3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttach()
    {
        Camera main = Camera.main;
        if (main != null && main.GetComponent<PlayerCameraController>() == null)
            main.gameObject.AddComponent<PlayerCameraController>();
    }

    private Vector3 _offset;
    private Vector3 _followVelocity;
    private Vector3 _lookAhead;
    private Vector3 _lookAheadVelocity;
    private float _baseFov;
    private float _fovKick;
    private float _shake;
    private PlayerManager _player;
    private bool _initialized;

    private void Start()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        _baseFov = cam != null && !cam.orthographic ? cam.fieldOfView : 0f;
    }

    private void OnDisable()
    {
        if (_player == null) return;
        _player.OnDashStarted -= HandleDashStarted;
        _player.OnDashDodged -= HandleDashDodged;
    }

    private void Bind()
    {
        _player = PlayerManager.Instance;
        if (_player == null) return;
        if (target == null) target = _player.transform;
        _offset = transform.position - target.position;
        _player.OnDashStarted += HandleDashStarted;
        _player.OnDashDodged += HandleDashDodged;
        _initialized = true;
    }

    private void HandleDashStarted(Vector3 direction)
    {
        _fovKick = dashFovKick;
        _shake = Mathf.Max(_shake, dashStartShake);
    }

    private void HandleDashDodged() => _shake = Mathf.Max(_shake, dodgeShake);

    public void AddShake(float amount) => _shake = Mathf.Max(_shake, amount);

    private void LateUpdate()
    {
        if (!_initialized)
        {
            Bind();
            if (!_initialized) return;
        }
        if (target == null) return;

        float dt = Time.deltaTime;
        Vector3 velocity = _player.moveVelocity;
        float reach = _player.isDashing ? dashLookAhead : lookAheadDistance;
        Vector3 desiredAhead = velocity.sqrMagnitude > 0.01f ? velocity.normalized * reach * Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.01f, _player.speed)) : Vector3.zero;
        _lookAhead = Vector3.SmoothDamp(_lookAhead, desiredAhead, ref _lookAheadVelocity, lookAheadSmoothTime);

        float zoom = _player.isAirborne ? airborneZoom : 0f;
        Vector3 desired = target.position + _lookAhead + _offset * (1f + zoom * 0.02f);
        Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref _followVelocity, followSmoothTime);

        if (_shake > 0.001f)
        {
            pos += Random.insideUnitSphere * _shake;
            _shake = Mathf.Lerp(_shake, 0f, shakeDecay * dt);
        }
        transform.position = pos;

        if (cam != null && !cam.orthographic)
        {
            _fovKick = Mathf.Lerp(_fovKick, 0f, fovReturnSpeed * dt);
            cam.fieldOfView = _baseFov + _fovKick;
        }
    }
}
