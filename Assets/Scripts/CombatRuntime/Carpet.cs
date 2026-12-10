using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class Carpet : MonoBehaviour
{
    private const int MaxCarpets = 4;

    private static readonly int CountId = Shader.PropertyToID("_CarpetCount");
    private static readonly int DataId = Shader.PropertyToID("_CarpetData");
    private static readonly int FieldId = Shader.PropertyToID("_CarpetField");
    private static readonly int BorderId = Shader.PropertyToID("_CarpetBorder");
    private static readonly int AccentId = Shader.PropertyToID("_CarpetAccent");
    private static readonly int LineId = Shader.PropertyToID("_CarpetLine");
    private static readonly int ShapeId = Shader.PropertyToID("_CarpetShape");
    private static readonly int SoftId = Shader.PropertyToID("_CarpetSoft");

    private static readonly List<Carpet> Active = new List<Carpet>();
    private static readonly Vector4[] Data = new Vector4[MaxCarpets];
    private static readonly Vector4[] Field = new Vector4[MaxCarpets];
    private static readonly Vector4[] Border = new Vector4[MaxCarpets];
    private static readonly Vector4[] Accent = new Vector4[MaxCarpets];
    private static readonly Vector4[] Line = new Vector4[MaxCarpets];
    private static readonly Vector4[] Shape = new Vector4[MaxCarpets];
    private static readonly Vector4[] Soft = new Vector4[MaxCarpets];
    private static int _lastPushFrame = -1;

    public float radius = 6f;
    public float heightRange = 3f;

    public Color fieldColor = new Color(0.5f, 0.2f, 0.18f, 1f);
    public Color borderColor = new Color(0.2f, 0.25f, 0.36f, 1f);
    public Color accentColor = new Color(0.9f, 0.8f, 0.58f, 1f);
    public Color lineColor = new Color(0.75f, 0.62f, 0.35f, 1f);

    [Range(4, 48)] public float motifCount = 16f;
    [Range(16, 256)] public float fringeCount = 120f;
    [Range(0f, 0.15f)] public float fringeSize = 0.05f;
    [Range(0f, 0.3f)] public float weave = 0.05f;
    [Range(0f, 0.1f)] public float wobble = 0.03f;
    [Range(0.005f, 0.2f)] public float softness = 0.06f;
    [Range(0f, 1f)] public float fade = 0.3f;

    public static Carpet Spawn(Vector3 position, float radius, Transform parent = null)
    {
        GameObject go = new GameObject("Carpet");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Carpet carpet = go.AddComponent<Carpet>();
        carpet.radius = radius;
        return carpet;
    }

    private void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
        PushAll();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
        UnityEditor.EditorApplication.update += EditorTick;
#endif
    }

    private void OnDisable()
    {
        Active.Remove(this);
        PushAll();
#if UNITY_EDITOR
        if (Active.Count == 0) UnityEditor.EditorApplication.update -= EditorTick;
#endif
    }

    private void LateUpdate()
    {
        if (Application.isPlaying) PushAll();
    }

#if UNITY_EDITOR
    private static void EditorTick()
    {
        if (!Application.isPlaying) PushAll();
    }

    private void OnValidate()
    {
        radius = Mathf.Max(0f, radius);
        UnityEditor.SceneView.RepaintAll();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.6f);
        Vector3 center = transform.position;
        const int steps = 64;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= steps; i++)
        {
            float angle = i / (float)steps * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
#endif

    public bool Contains(Vector3 worldPos)
    {
        Vector3 delta = worldPos - transform.position;
        return delta.x * delta.x + delta.z * delta.z <= radius * radius;
    }

    public Vector3 GetRandomPointInside()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float distance = Mathf.Sqrt(Random.value) * radius;
        return transform.position + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
    }

    private static Vector4 ToShaderColor(Color color)
    {
        Color converted = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        return new Vector4(converted.r, converted.g, converted.b, 1f);
    }

    private static void PushAll()
    {
        if (Application.isPlaying)
        {
            if (_lastPushFrame == Time.frameCount) return;
            _lastPushFrame = Time.frameCount;
        }

        int count = 0;
        for (int i = 0; i < Active.Count && count < MaxCarpets; i++)
        {
            Carpet carpet = Active[i];
            if (carpet == null) continue;

            Vector3 position = carpet.transform.position;
            Data[count] = new Vector4(position.x, position.y, position.z, carpet.radius);
            Field[count] = ToShaderColor(carpet.fieldColor);
            Border[count] = ToShaderColor(carpet.borderColor);
            Accent[count] = ToShaderColor(carpet.accentColor);
            Line[count] = ToShaderColor(carpet.lineColor);
            Shape[count] = new Vector4(carpet.motifCount, carpet.fringeCount, carpet.fringeSize, carpet.weave);
            Soft[count] = new Vector4(carpet.wobble, carpet.softness, carpet.fade, carpet.heightRange);
            count++;
        }

        Shader.SetGlobalFloat(CountId, count);
        if (count == 0) return;
        Shader.SetGlobalVectorArray(DataId, Data);
        Shader.SetGlobalVectorArray(FieldId, Field);
        Shader.SetGlobalVectorArray(BorderId, Border);
        Shader.SetGlobalVectorArray(AccentId, Accent);
        Shader.SetGlobalVectorArray(LineId, Line);
        Shader.SetGlobalVectorArray(ShapeId, Shape);
        Shader.SetGlobalVectorArray(SoftId, Soft);
    }
}
