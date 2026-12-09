using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// ซ่อนผนัง/เพดานอัตโนมัติเมื่อกล้องอยู่นอกด้านนั้น (One-Way Visibility)
/// รองรับทั้ง URP (Unity 6), Built-in Pipeline, Scene View และ WebGL
/// </summary>
[ExecuteAlways]
public class OneWayWall : MonoBehaviour
{
    [Tooltip("ทิศทาง Normal ที่ชี้เข้าด้านในห้อง (เช่น ผนังทิศเหนือ z=+7 จะมี inwardNormal = 0, 0, -1)")]
    public Vector3 inwardNormal = Vector3.back;

    [Tooltip("ระยะเผื่อก่อนเริ่มซ่อนผนัง")]
    public float hideThreshold = 0.05f;

    private readonly List<MeshRenderer> opaqueRenderers = new List<MeshRenderer>();
    private readonly List<MeshRenderer> transparentRenderers = new List<MeshRenderer>();
    private bool cached = false;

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
        SetWallVisible(true);
    }

    public void CacheRenderers()
    {
        opaqueRenderers.Clear();
        transparentRenderers.Clear();

        MeshRenderer[] all = GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in all)
        {
            if (mr == null) continue;
            Material mat = mr.sharedMaterial;
            if (mat != null && mat.renderQueue >= 2500)
            {
                transparentRenderers.Add(mr);
            }
            else
            {
                opaqueRenderers.Add(mr);
            }
        }
        cached = true;
    }

    void Update()
    {
        if (Application.isPlaying && Camera.main != null)
        {
            UpdateVisibilityForCamera(Camera.main);
        }
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (cam == null) return;
        if (cam.cameraType == CameraType.Game || cam.cameraType == CameraType.SceneView)
        {
            UpdateVisibilityForCamera(cam);
        }
    }

    private void OnCameraPreCull(Camera cam)
    {
        if (cam == null) return;
        if (cam.cameraType == CameraType.Game || cam.cameraType == CameraType.SceneView)
        {
            UpdateVisibilityForCamera(cam);
        }
    }

    private void UpdateVisibilityForCamera(Camera cam)
    {
        if (!cached || (opaqueRenderers.Count == 0 && transparentRenderers.Count == 0))
        {
            CacheRenderers();
        }

        Vector3 worldNormal = transform.TransformDirection(inwardNormal).normalized;
        float signedDistance = Vector3.Dot(worldNormal, cam.transform.position - transform.position);

        // ถ้ากล้องอยู่ฝั่งด้านในของผนัง (signedDistance > hideThreshold) ให้แสดงผนัง
        // ถ้ากล้องอยู่นอกผนัง (มองทะลุเข้ามาในห้อง) ให้ซ่อนผนังแต่คงเงาไว้
        bool visible = signedDistance > hideThreshold;
        SetWallVisible(visible);
    }

    private void SetWallVisible(bool visible)
    {
        ShadowCastingMode mode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;

        for (int i = 0; i < opaqueRenderers.Count; i++)
        {
            if (opaqueRenderers[i] != null)
            {
                opaqueRenderers[i].shadowCastingMode = mode;
            }
        }

        for (int i = 0; i < transparentRenderers.Count; i++)
        {
            if (transparentRenderers[i] != null)
            {
                transparentRenderers[i].enabled = visible;
            }
        }
    }
}
