using UnityEngine;

public class TitleCameraOrbit : MonoBehaviour
{
    public float radius = 34f;
    public float height = 15f;
    public float degreesPerSecond = 3.5f;
    public Vector3 center = Vector3.zero;

    private float _angle = 25f;

    private void LateUpdate()
    {
        _angle += degreesPerSecond * Time.unscaledDeltaTime;
        float rad = _angle * Mathf.Deg2Rad;
        float bob = Mathf.Sin(Time.unscaledTime * 0.23f) * 1.8f;
        transform.position = center + new Vector3(Mathf.Cos(rad) * radius, height + bob, Mathf.Sin(rad) * radius);
        transform.LookAt(center);
    }
}
