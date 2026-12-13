using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class IndirectSpriteRenderer : IDisposable
{
    private static readonly int InstanceBufferId = Shader.PropertyToID("_InstanceBuffer");
    private static readonly int ClipBufferId = Shader.PropertyToID("_ClipLutBuffer");
    private static readonly int AtlasId = Shader.PropertyToID("_SpriteAtlas");
    private static readonly int TimeId = Shader.PropertyToID("_GlobalTime");
    private static readonly int CameraRightId = Shader.PropertyToID("_MainCamRight");
    private static readonly int CameraUpId = Shader.PropertyToID("_MainCamBillboardUp");
    private static readonly int CameraForwardXZId = Shader.PropertyToID("_MainCamFwdXZ");
    private static readonly int CameraRightXZId = Shader.PropertyToID("_MainCamRightXZ");

    private readonly GraphicsBuffer[] _instanceBuffers = new GraphicsBuffer[3];
    private readonly GraphicsBuffer[] _argumentBuffers = new GraphicsBuffer[3];
    private readonly GraphicsBuffer.IndirectDrawIndexedArgs[] _args = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
    private readonly Plane[] _cameraPlanes = new Plane[6];
    private readonly MaterialPropertyBlock _properties = new();
    private NativeArray<float4> _planes;
    private NativeArray<SpriteInstanceData> _instances;
    private NativeReference<int2> _counts;
    private NativeReference<float3> _boundsMin;
    private NativeReference<float3> _boundsMax;
    private SpriteShadowVolume _shadow;
    private GraphicsBuffer _clips;
    private Texture2DArray _atlas;
    private Mesh _quad;
    private Material _material;
    private RenderParams _renderParams;
    private Light _cachedSun;
    private bool _searchedSun;
    private float3 _up;
    private int _frame;

    private const int GhostCapacity = 256;
    private readonly GraphicsBuffer[] _ghostBuffers = new GraphicsBuffer[3];
    private readonly GraphicsBuffer[] _ghostArgumentBuffers = new GraphicsBuffer[3];
    private readonly GraphicsBuffer.IndirectDrawIndexedArgs[] _ghostArgs = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
    private readonly MaterialPropertyBlock _ghostProperties = new();
    private readonly SpriteInstanceData[] _ghostInstances = new SpriteInstanceData[GhostCapacity];
    private readonly float[] _ghostDepths = new float[GhostCapacity];
    private Material _ghostMaterial;
    private RenderParams _ghostParams;
    private float3 _cameraForward;
    private int _ghostFrame;
    private int _ghostCount;

    public int clipCount { get; private set; }
    public int visibleCount { get; private set; }
    public int submittedCount { get; private set; }

    public IndirectSpriteRenderer(Shader shader, Texture2DArray atlas, Texture2D[] sheets, SpriteClip[] clips,
        int capacity, int layer, bool useRectangleSprites)
    {
        try
        {
            if (Marshal.SizeOf<SpriteInstanceData>() != SpriteInstanceData.Stride ||
                Marshal.SizeOf<AnimClipMeta>() != AnimClipMeta.Stride)
                throw new InvalidOperationException("Sprite buffer layout differs from the shader.");

            _atlas = !useRectangleSprites && !atlas ? SpriteAtlasBaker.Bake(sheets) : null;
            var texture = atlas ? atlas : _atlas;
            var clipData = useRectangleSprites ? SpriteAtlasBaker.BakeClips(null, 1) :
                SpriteAtlasBaker.BakeClips(clips, texture.depth, sheets, texture.width, texture.height);
            clipCount = clipData.Length;

            _instances = new NativeArray<SpriteInstanceData>(capacity, Allocator.Persistent);
            _planes = new NativeArray<float4>(6, Allocator.Persistent);
            _counts = new NativeReference<int2>(Allocator.Persistent);
            _boundsMin = new NativeReference<float3>(Allocator.Persistent);
            _boundsMax = new NativeReference<float3>(Allocator.Persistent);
            _clips = new GraphicsBuffer(GraphicsBuffer.Target.Structured, clipCount, AnimClipMeta.Stride);
            _clips.SetData(clipData);
            for (int i = 0; i < _instanceBuffers.Length; i++)
            {
                _instanceBuffers[i] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity,
                    SpriteInstanceData.Stride);
                _argumentBuffers[i] = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                    GraphicsBuffer.IndirectDrawIndexedArgs.size);
            }

            float halfWidth = useRectangleSprites ? 0.34f : 0.5f;
            _quad = new Mesh
            {
                name = "Indirect Sprite Quad",
                vertices = new[] { new Vector3(-halfWidth, 0f), new Vector3(-halfWidth, 1f),
                    new Vector3(halfWidth, 1f), new Vector3(halfWidth, 0f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            _quad.UploadMeshData(true);
            _args[0].indexCountPerInstance = _quad.GetIndexCount(0);
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };

            if (useRectangleSprites)
                _material.EnableKeyword("_TEMPORARY_RECTANGLES");
            else
                _properties.SetTexture(AtlasId, texture);
            _properties.SetBuffer(ClipBufferId, _clips);
            _renderParams = new RenderParams(_material)
            {
                layer = layer,
                matProps = _properties,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.On
            };

            for (int i = 0; i < _ghostBuffers.Length; i++)
            {
                _ghostBuffers[i] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, GhostCapacity,
                    SpriteInstanceData.Stride);
                _ghostArgumentBuffers[i] = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                    GraphicsBuffer.IndirectDrawIndexedArgs.size);
            }
            _ghostArgs[0].indexCountPerInstance = _quad.GetIndexCount(0);
            _ghostMaterial = new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };
            _ghostMaterial.EnableKeyword("_GHOST_BLEND");
            if (useRectangleSprites)
                _ghostMaterial.EnableKeyword("_TEMPORARY_RECTANGLES");
            else
                _ghostProperties.SetTexture(AtlasId, texture);
            _ghostMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _ghostMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _ghostMaterial.SetFloat("_ZWriteMode", 0f);
            _ghostMaterial.renderQueue = (int)RenderQueue.Transparent;
            _ghostProperties.SetBuffer(ClipBufferId, _clips);
            _ghostParams = new RenderParams(_ghostMaterial)
            {
                layer = layer,
                matProps = _ghostProperties,
                receiveShadows = true,
                shadowCastingMode = ShadowCastingMode.Off
            };
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Prepare(Camera camera, float time, float minReceiverY = float.NegativeInfinity)
    {
        var cameraTransform = camera.transform;
        var right = cameraTransform.right;
        var up = cameraTransform.up;
        var forward = cameraTransform.forward;
        var rightXZ = new Vector2(right.x, right.z).normalized;
        if (rightXZ.sqrMagnitude < 0.5f)
            rightXZ = Vector2.right;
        var forwardXZ = new Vector2(forward.x, forward.z).normalized;
        if (forwardXZ.sqrMagnitude < 0.5f)
            forwardXZ = new Vector2(-rightXZ.y, rightXZ.x);
        _up = new float3(up.x, up.y, up.z);

        Shader.SetGlobalFloat(TimeId, time);
        Shader.SetGlobalVector(CameraRightId, right);
        Shader.SetGlobalVector(CameraUpId, up);
        Shader.SetGlobalVector(CameraForwardXZId, new Vector4(forwardXZ.x, forwardXZ.y, 0f, 0f));
        Shader.SetGlobalVector(CameraRightXZId, new Vector4(rightXZ.x, rightXZ.y, 0f, 0f));
        _renderParams.camera = camera;
        _ghostParams.camera = camera;
        _cameraForward = new float3(forward.x, forward.y, forward.z);

        _shadow = default;
        var sun = ResolveSunLight();
        if (sun && sun.shadows != LightShadows.None && sun.shadowStrength > 0f &&
            QualitySettings.shadows != UnityEngine.ShadowQuality.Disable &&
            GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline &&
            pipeline.supportsMainLightShadows &&
            (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData) || cameraData.renderShadows))
        {
            float shadowDistance = Mathf.Min(pipeline.shadowDistance, camera.farClipPlane);
            if (shadowDistance > 0f)
            {
                var lightDirection = sun.transform.forward;
                var cameraPosition = cameraTransform.position;
                _shadow = new SpriteShadowVolume
                {
                    farPlane = new float4(-forward.x, -forward.y, -forward.z,
                        Vector3.Dot(forward, cameraPosition) + shadowDistance),
                    direction = new float3(lightDirection.x, lightDirection.y, lightDirection.z),
                    maxDistance = shadowDistance,
                    minReceiverY = minReceiverY
                };
            }
        }

        GeometryUtility.CalculateFrustumPlanes(camera, _cameraPlanes);
        for (int i = 0; i < _cameraPlanes.Length; i++)
        {
            var plane = _cameraPlanes[i];
            _planes[i] = new float4(plane.normal.x, plane.normal.y, plane.normal.z, plane.distance);
        }
    }

    private Light ResolveSunLight()
    {
        var sun = RenderSettings.sun;
        if (IsActiveDirectionalLight(sun))
            return sun;
        if (IsActiveDirectionalLight(_cachedSun))
            return _cachedSun;
        if (_searchedSun && !_cachedSun)
            return null;

        _searchedSun = true;
        _cachedSun = null;
        float brightest = -1f;
        foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!IsActiveDirectionalLight(light) || light.intensity <= brightest)
                continue;
            brightest = light.intensity;
            _cachedSun = light;
        }
        return _cachedSun;
    }

    private static bool IsActiveDirectionalLight(Light light) =>
        light && light.isActiveAndEnabled && light.type == LightType.Directional;

    private void ClearWorld()
    {
        _counts.Value = default;
        _boundsMin.Value = new float3(float.PositiveInfinity);
        _boundsMax.Value = new float3(float.NegativeInfinity);
    }

    public void Render(EnemyWorld world, List<IndirectSpriteActor> actors, float time, float deltaTime)
    {
        if (world == null)
            ClearWorld();
        else
            new CullAndPackSpritesJob
        {
            positions = world.positions.AsArray(),
            facingDirs = world.facingDirs.AsArray(),
            scales = world.scales.AsArray(),
            stateStartTimes = world.stateStartTimes.AsArray(),
            animSpeeds = world.animSpeeds.AsArray(),
            clipIndices = world.clipIndices.AsArray(),
            flags = world.flags.AsArray(),
            planes = _planes,
            instances = _instances,
            counts = _counts,
            boundsMin = _boundsMin,
            boundsMax = _boundsMax,
            shadow = _shadow,
            billboardUp = _up,
            clipCount = clipCount
        }.Schedule().Complete();

        _ghostCount = 0;
        var counts = _counts.Value;
        int count = counts.x;
        visibleCount = counts.y;
        float3 min = _boundsMin.Value;
        float3 max = _boundsMax.Value;
        for (int i = 0; i < actors.Count; i++)
        {
            var actor = actors[i];
            if (!actor || !actor.isActiveAndEnabled || actor.clipIndex >= clipCount)
                continue;
            var sprite = actor.Sample(time, deltaTime);
            if (count == _instances.Length || sprite.scale <= 0f ||
                !CullAndPackSpritesJob.IntersectsFrustum(sprite.worldPos, sprite.scale, _up, _planes,
                    _shadow, out bool visible))
                continue;
            visibleCount += math.select(0, 1, visible);
            _instances[count++] = sprite;
            CullAndPackSpritesJob.GrowBounds(sprite.worldPos, sprite.scale, _up, ref min, ref max);

            for (int g = actor.ghosts.Count - 1; g >= 0; g--)
            {
                var ghost = actor.ghosts[g];
                if (time - ghost.spawnTime >= ghost.life)
                {
                    actor.ghosts.RemoveAt(g);
                    continue;
                }
                if (_ghostCount == GhostCapacity) continue;
                var ghostSprite = actor.SampleGhost(ghost, time);
                _ghostInstances[_ghostCount] = ghostSprite;
                _ghostDepths[_ghostCount] = math.dot(ghostSprite.worldPos, _cameraForward);
                _ghostCount++;
            }
        }

        DrawGhosts();
        submittedCount = count;
        if (count == 0)
            return;

        var instances = _instanceBuffers[_frame];
        var args = _argumentBuffers[_frame];
        instances.SetData(_instances, 0, 0, count);
        _args[0].instanceCount = (uint)count;
        args.SetData(_args);
        _properties.SetBuffer(InstanceBufferId, instances);
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(min.x, min.y, min.z), new Vector3(max.x, max.y, max.z));
        _renderParams.worldBounds = bounds;
        Graphics.RenderMeshIndirect(_renderParams, _quad, args);
        _frame = (_frame + 1) % _instanceBuffers.Length;
    }

    private void DrawGhosts()
    {
        if (_ghostCount == 0) return;

        for (int i = 1; i < _ghostCount; i++)
        {
            var data = _ghostInstances[i];
            float depth = _ghostDepths[i];
            int j = i - 1;
            while (j >= 0 && _ghostDepths[j] < depth)
            {
                _ghostInstances[j + 1] = _ghostInstances[j];
                _ghostDepths[j + 1] = _ghostDepths[j];
                j--;
            }
            _ghostInstances[j + 1] = data;
            _ghostDepths[j + 1] = depth;
        }

        float3 min = new float3(float.PositiveInfinity);
        float3 max = new float3(float.NegativeInfinity);
        for (int i = 0; i < _ghostCount; i++)
            CullAndPackSpritesJob.GrowBounds(_ghostInstances[i].worldPos, _ghostInstances[i].scale, _up, ref min, ref max);

        var instances = _ghostBuffers[_ghostFrame];
        var args = _ghostArgumentBuffers[_ghostFrame];
        instances.SetData(_ghostInstances, 0, 0, _ghostCount);
        _ghostArgs[0].instanceCount = (uint)_ghostCount;
        args.SetData(_ghostArgs);
        _ghostProperties.SetBuffer(InstanceBufferId, instances);
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(min.x, min.y, min.z), new Vector3(max.x, max.y, max.z));
        _ghostParams.worldBounds = bounds;
        Graphics.RenderMeshIndirect(_ghostParams, _quad, args);
        _ghostFrame = (_ghostFrame + 1) % _ghostBuffers.Length;
    }

    public void Dispose()
    {
        foreach (var buffer in _ghostBuffers)
            buffer?.Dispose();
        foreach (var buffer in _ghostArgumentBuffers)
            buffer?.Dispose();
        DestroyObject(_ghostMaterial);
        foreach (var buffer in _instanceBuffers)
            buffer?.Dispose();
        foreach (var buffer in _argumentBuffers)
            buffer?.Dispose();
        _clips?.Dispose();
        if (_planes.IsCreated) _planes.Dispose();
        if (_instances.IsCreated) _instances.Dispose();
        if (_counts.IsCreated) _counts.Dispose();
        if (_boundsMin.IsCreated) _boundsMin.Dispose();
        if (_boundsMax.IsCreated) _boundsMax.Dispose();
        DestroyObject(_quad);
        DestroyObject(_material);
        DestroyObject(_atlas);
    }

    private static void DestroyObject(UnityEngine.Object target)
    {
        if (!target)
            return;
        if (Application.isPlaying)
            UnityEngine.Object.Destroy(target);
        else
            UnityEngine.Object.DestroyImmediate(target);
    }
}
