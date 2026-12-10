using UnityEngine;

public class NatureZoneRenderer : MonoBehaviour
{
    private const int MaxZones = 4;

    private static readonly int CountId = Shader.PropertyToID("_NatureZoneCount");
    private static readonly int DataId = Shader.PropertyToID("_NatureZoneData");
    private static readonly int ProfileId = Shader.PropertyToID("_NatureZoneProfile");

    private static NatureZoneRenderer _instance;

    private Texture2D _texture;
    private readonly Vector4[] _data = new Vector4[MaxZones];
    private readonly float[] _pixels = new float[NatureZone.ProfileSamples * MaxZones];
    private int _lastCount;

    public static void Ensure()
    {
        if (_instance != null) return;

        GameObject go = new GameObject("NatureZoneRenderer");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<NatureZoneRenderer>();
        go.AddComponent<NatureZoneGrassField>();
    }

    private void Awake()
    {
        _texture = new Texture2D(NatureZone.ProfileSamples, MaxZones, TextureFormat.RFloat, false, true);
        _texture.wrapModeU = TextureWrapMode.Repeat;
        _texture.wrapModeV = TextureWrapMode.Clamp;
        _texture.filterMode = FilterMode.Bilinear;
        _texture.hideFlags = HideFlags.HideAndDontSave;
        Shader.SetGlobalTexture(ProfileId, _texture);
        Shader.SetGlobalFloat(CountId, 0f);
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(CountId, 0f);
        if (_texture != null) Destroy(_texture);
        if (_instance == this) _instance = null;
    }

    private void LateUpdate()
    {
        int count = 0;
        for (int i = 0; i < NatureZone.ActiveZones.Count && count < MaxZones; i++)
        {
            NatureZone zone = NatureZone.ActiveZones[i];
            if (zone == null) continue;

            Vector3 position = zone.transform.position;
            _data[count] = new Vector4(position.x, position.y, position.z, zone.displayRadius);
            System.Array.Copy(zone.profile, 0, _pixels, count * NatureZone.ProfileSamples, NatureZone.ProfileSamples);
            count++;
        }

        if (count == 0 && _lastCount == 0) return;
        _lastCount = count;

        if (count > 0)
        {
            _texture.SetPixelData(_pixels, 0);
            _texture.Apply(false);
            Shader.SetGlobalVectorArray(DataId, _data);
        }
        Shader.SetGlobalFloat(CountId, count);
    }
}
