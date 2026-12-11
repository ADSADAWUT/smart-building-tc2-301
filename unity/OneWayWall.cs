using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// ระบบ One-Way Visibility แบบค่อยๆ เฟดหายอย่างสมูท (Smooth Fade)
/// ตรวจจับแกนความบางของกำแพง/เพดาน (Thinnest Axis of Bounds) เทียบกับจุดกึ่งกลางห้อง
/// ทำให้รู้ทิศด้านในห้องถูกต้อง 100% แม้ห้องจะยาวหรือย้ายตำแหน่งกำแพง/ประตู
/// </summary>
[ExecuteAlways]
public class OneWayWall : MonoBehaviour
{
    [Header("Auto Orientation")]
    public bool autoDetectInward = true;
    public Transform roomRoot;
    public Vector3 roomCenterOffset = new Vector3(0f, 1.5f, 0f);
    public Vector3 manualInwardNormal = Vector3.back;

    [Header("Smooth Fade Settings")]
    [Tooltip("ความเร็วในการค่อยๆ เฟดกำแพงเมื่อหมุนมุมกล้อง")]
    public float fadeSpeed = 7.0f;
    public float fadeOutDistance = -0.25f;
    public float fadeInDistance = 1.10f;

    [Tooltip("Material ต้นแบบชนิด Transparent ของ URP")]
    public Material transparentTemplate;

    private class RendererSlot
    {
        public MeshRenderer renderer;
        public Material originalMat;
        public Material runtimeFadeMat;
        public Color baseColor;
        public bool hasEmission;
        public Color baseEmission;
        public bool originallyTransparent;
    }

    private readonly List<RendererSlot> slots = new List<RendererSlot>();
    private readonly Dictionary<Material, Material> sharedFadeClones = new Dictionary<Material, Material>();
    private Vector3 cachedPlanePoint;
    private Vector3 cachedWorldInwardNormal = Vector3.forward;
    private bool isCached = false;

    private float currentAlpha = 1f;
    private float targetAlpha = 1f;
    private bool alphaInitialized = false;

    void OnEnable()
    {
        CacheRenderers();
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        Camera.onPreCull += OnCameraPreCull;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        Camera.onPreCull -= OnCameraPreCull;
        RestoreOriginalMaterials(true);
    }

    void OnDestroy()
    {
        CleanupRuntimeMaterials();
    }

    public void CacheRenderers()
    {
        CleanupRuntimeMaterials();
        slots.Clear();

        if (roomRoot == null)
        {
            GameObject found = GameObject.Find("TC2_301_Room");
            roomRoot = found != null ? found.transform : transform.root;
        }

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in renderers)
        {
            if (mr == null || mr.sharedMaterial == null) continue;

            Material orig = mr.sharedMaterial;
            Color col = orig.HasProperty("_BaseColor") ? orig.GetColor("_BaseColor") : orig.color;
            bool emissive = orig.IsKeywordEnabled("_EMISSION") && orig.HasProperty("_EmissionColor");
            Color emCol = emissive ? orig.GetColor("_EmissionColor") : Color.black;

            slots.Add(new RendererSlot
            {
                renderer = mr,
                originalMat = orig,
                runtimeFadeMat = null,
                baseColor = col,
                hasEmission = emissive,
                baseEmission = emCol,
                originallyTransparent = orig.renderQueue >= 2500
            });
        }

        RecalculateWallPlaneAndNormal();
        isCached = true;
    }

    /// <summary>
    /// หาแนวระนาบกำแพงจากแกนที่บางที่สุดของ Bounds รวม (เช่น กำแพงยาว 22.4m สูง 3.5m หนา 0.3m -> แกนบางสุดคือความหนา)
    /// แล้วชี้ Normal เข้าหาจุดกึ่งกลางห้องเสมอ จึงไม่มีทางเพี้ยนแม้มีประตูหรือของตกแต่งอยู่ริมกำแพง
    /// </summary>
    public void RecalculateWallPlaneAndNormal()
    {
        Bounds combined = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;

        for (int i = 0; i < slots.Count; i++)
        {
            MeshRenderer mr = slots[i].renderer;
            if (mr == null) continue;
            Bounds b = mr.bounds;
            if (b.size.sqrMagnitude < 0.0001f) continue;

            if (!hasBounds)
            {
                combined = b;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(b);
            }
        }

        cachedPlanePoint = hasBounds ? combined.center : transform.position;

        if (!autoDetectInward || !hasBounds)
        {
            cachedWorldInwardNormal = transform.TransformDirection(manualInwardNormal).normalized;
            return;
        }

        Vector3 roomCenter = roomRoot != null
            ? roomRoot.TransformPoint(roomCenterOffset)
            : roomCenterOffset;

        Vector3 size = combined.size;
        Vector3 toRoomCenter = roomCenter - cachedPlanePoint;

        if (size.y <= size.x && size.y <= size.z)
        {
            // เพดาน (บางในแนวแกน Y)
            float signY = toRoomCenter.y >= 0f ? 1f : -1f;
            cachedWorldInwardNormal = new Vector3(0f, signY, 0f);
        }
        else if (size.x <= size.z)
        {
            // กำแพงฝั่งซ้าย/ขวา (บางในแนวแกน X)
            float signX = toRoomCenter.x >= 0f ? 1f : -1f;
            cachedWorldInwardNormal = new Vector3(signX, 0f, 0f);
        }
        else
        {
            // กำแพงหน้าห้อง/หลังห้อง (บางในแนวแกน Z)
            float signZ = toRoomCenter.z >= 0f ? 1f : -1f;
            cachedWorldInwardNormal = new Vector3(0f, 0f, signZ);
        }
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        if (!isCached) CacheRenderers();

        RecalculateWallPlaneAndNormal();

        Camera cam = Camera.main;
        if (cam == null) return;

        targetAlpha = ComputeTargetAlpha(cam);

        if (!alphaInitialized)
        {
            currentAlpha = targetAlpha;
            alphaInitialized = true;
        }
        else
        {
            currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, 1f - Mathf.Exp(-fadeSpeed * 1.4f * Time.deltaTime));
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * 0.35f * Time.deltaTime);
        }

        if (currentAlpha < 0.008f) currentAlpha = 0f;
        if (currentAlpha > 0.992f) currentAlpha = 1f;

        ApplySmoothAlpha(currentAlpha);
    }

    private float ComputeTargetAlpha(Camera cam)
    {
        float signedDist = Vector3.Dot(cachedWorldInwardNormal, cam.transform.position - cachedPlanePoint);
        float denom = Mathf.Max(0.05f, fadeInDistance - fadeOutDistance);
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((signedDist - fadeOutDistance) / denom));
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        HandleEditorPreview(cam);
    }

    private void OnCameraPreCull(Camera cam)
    {
        HandleEditorPreview(cam);
    }

    private void HandleEditorPreview(Camera cam)
    {
        if (Application.isPlaying || cam == null) return;
        if (cam.cameraType != CameraType.SceneView && cam.cameraType != CameraType.Game) return;

        if (!isCached) CacheRenderers();
        RecalculateWallPlaneAndNormal();

        bool visible = ComputeTargetAlpha(cam) > 0.45f;
        RestoreOriginalMaterials(visible);
    }

    private void SyncDynamicMaterialChanges()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            RendererSlot s = slots[i];
            if (s.renderer == null) continue;
            Material cur = s.renderer.sharedMaterial;
            if (cur != null && cur != s.originalMat && cur != s.runtimeFadeMat)
            {
                s.originalMat = cur;
                s.runtimeFadeMat = null;
                s.baseColor = cur.HasProperty("_BaseColor") ? cur.GetColor("_BaseColor") : cur.color;
                s.hasEmission = cur.IsKeywordEnabled("_EMISSION") && cur.HasProperty("_EmissionColor");
                s.baseEmission = s.hasEmission ? cur.GetColor("_EmissionColor") : Color.black;
                s.originallyTransparent = cur.renderQueue >= 2500;
            }
        }
    }

    private void ApplySmoothAlpha(float alpha)
    {
        SyncDynamicMaterialChanges();

        if (alpha <= 0.01f)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                RendererSlot s = slots[i];
                if (s.renderer == null) continue;

                if (s.originallyTransparent || s.hasEmission)
                {
                    s.renderer.enabled = false;
                }
                else
                {
                    s.renderer.sharedMaterial = s.originalMat;
                    s.renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    s.renderer.enabled = true;
                }
            }
            return;
        }

        if (alpha >= 0.99f)
        {
            RestoreOriginalMaterials(true);
            return;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            RendererSlot s = slots[i];
            if (s.renderer == null) continue;

            Material fadeMat = GetOrCreateFadeClone(s);
            Color c = s.baseColor;
            c.a = s.baseColor.a * alpha;

            fadeMat.color = c;
            if (fadeMat.HasProperty("_BaseColor")) fadeMat.SetColor("_BaseColor", c);

            if (s.hasEmission && fadeMat.HasProperty("_EmissionColor"))
            {
                fadeMat.EnableKeyword("_EMISSION");
                fadeMat.SetColor("_EmissionColor", s.baseEmission * alpha);
            }

            s.renderer.sharedMaterial = fadeMat;
            s.renderer.shadowCastingMode = s.originallyTransparent ? ShadowCastingMode.Off : ShadowCastingMode.On;
            s.renderer.enabled = true;
        }
    }

    private Material GetOrCreateFadeClone(RendererSlot s)
    {
        if (s.runtimeFadeMat != null) return s.runtimeFadeMat;

        if (!sharedFadeClones.TryGetValue(s.originalMat, out Material clone) || clone == null)
        {
            if (transparentTemplate != null)
            {
                clone = new Material(transparentTemplate);
                clone.name = s.originalMat.name + "_FadeClone";
                if (s.originalMat.HasProperty("_Smoothness") && clone.HasProperty("_Smoothness"))
                    clone.SetFloat("_Smoothness", s.originalMat.GetFloat("_Smoothness"));
                if (s.originalMat.HasProperty("_Metallic") && clone.HasProperty("_Metallic"))
                    clone.SetFloat("_Metallic", s.originalMat.GetFloat("_Metallic"));
            }
            else
            {
                clone = new Material(s.originalMat);
                clone.name = s.originalMat.name + "_FadeClone";
                ConfigureMaterialTransparent(clone);
            }
            sharedFadeClones[s.originalMat] = clone;
        }

        s.runtimeFadeMat = clone;
        return clone;
    }

    private static void ConfigureMaterialTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private void RestoreOriginalMaterials(bool visible)
    {
        SyncDynamicMaterialChanges();
        ShadowCastingMode opaqueMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;

        for (int i = 0; i < slots.Count; i++)
        {
            RendererSlot s = slots[i];
            if (s.renderer == null || s.originalMat == null) continue;

            s.renderer.sharedMaterial = s.originalMat;
            if (s.originallyTransparent)
            {
                s.renderer.shadowCastingMode = ShadowCastingMode.Off;
                s.renderer.enabled = visible;
            }
            else
            {
                s.renderer.shadowCastingMode = opaqueMode;
                s.renderer.enabled = true;
            }
        }
    }

    private void CleanupRuntimeMaterials()
    {
        foreach (KeyValuePair<Material, Material> kv in sharedFadeClones)
        {
            if (kv.Value != null)
            {
                if (Application.isPlaying) Destroy(kv.Value);
                else DestroyImmediate(kv.Value);
            }
        }
        sharedFadeClones.Clear();
    }
}
