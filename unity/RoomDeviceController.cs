using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ควบคุมอุปกรณ์ภายในห้อง TC2-301 (แอร์ 4 ตัว, ไฟเพดาน, พัดลมเติมอากาศ)
/// รับคำสั่งจากหน้าเว็บ React ผ่าน SendMessage("TC2_301_Room", ...)
/// </summary>
public class RoomDeviceController : MonoBehaviour
{
    [Header("Device States")]
    public bool acOn = true;
    public bool lightingOn = true;
    public bool ventilationOn = false;

    [Header("Scene References")]
    public List<Light> roomLights = new List<Light>();
    public List<MeshRenderer> lightTubeRenderers = new List<MeshRenderer>();
    public List<Transform> acLouvers = new List<Transform>();
    public List<MeshRenderer> acLedRenderers = new List<MeshRenderer>();
    public List<Transform> ventFanRotors = new List<Transform>();
    public List<MeshRenderer> ventLedRenderers = new List<MeshRenderer>();

    public Material lightOnMaterial;
    public Material lightOffMaterial;
    public Material ledOnMaterial;
    public Material ledOffMaterial;

    void Start()
    {
        ApplyACState();
        ApplyLightingState();
        ApplyVentilationState();
    }

    void Update()
    {
        if (ventilationOn)
        {
            for (int i = 0; i < ventFanRotors.Count; i++)
            {
                if (ventFanRotors[i] != null)
                {
                    ventFanRotors[i].Rotate(0f, 0f, 540f * Time.deltaTime, Space.Self);
                }
            }
        }
    }

    // เรียกจาก React: sendMessage('TC2_301_Room', 'SetAC', 'on' | 'off')
    public void SetAC(string state)
    {
        acOn = ParseBool(state);
        ApplyACState();
    }

    // เรียกจาก React: sendMessage('TC2_301_Room', 'SetLighting', 'on' | 'off')
    public void SetLighting(string state)
    {
        lightingOn = ParseBool(state);
        ApplyLightingState();
    }

    // เรียกจาก React: sendMessage('TC2_301_Room', 'SetVentilation', 'on' | 'off')
    public void SetVentilation(string state)
    {
        ventilationOn = ParseBool(state);
        ApplyVentilationState();
    }

    // เรียกจาก React: sendMessage('TC2_301_Room', 'ResetCamera', '')
    public void ResetCamera(string unused)
    {
        if (Camera.main != null)
        {
            RoomCameraController camCtrl = Camera.main.GetComponent<RoomCameraController>();
            if (camCtrl != null)
            {
                camCtrl.ResetView();
            }
        }
    }

    private void ApplyACState()
    {
        float flapAngle = acOn ? -35f : 0f;
        for (int i = 0; i < acLouvers.Count; i++)
        {
            if (acLouvers[i] != null)
            {
                acLouvers[i].localRotation = Quaternion.Euler(0f, 0f, flapAngle);
            }
        }

        if (ledOnMaterial != null && ledOffMaterial != null)
        {
            Material mat = acOn ? ledOnMaterial : ledOffMaterial;
            for (int i = 0; i < acLedRenderers.Count; i++)
            {
                if (acLedRenderers[i] != null) acLedRenderers[i].sharedMaterial = mat;
            }
        }
    }

    private void ApplyLightingState()
    {
        for (int i = 0; i < roomLights.Count; i++)
        {
            if (roomLights[i] != null) roomLights[i].enabled = lightingOn;
        }

        if (lightOnMaterial != null && lightOffMaterial != null)
        {
            Material mat = lightingOn ? lightOnMaterial : lightOffMaterial;
            for (int i = 0; i < lightTubeRenderers.Count; i++)
            {
                if (lightTubeRenderers[i] != null) lightTubeRenderers[i].sharedMaterial = mat;
            }
        }
    }

    private void ApplyVentilationState()
    {
        if (ledOnMaterial != null && ledOffMaterial != null)
        {
            Material mat = ventilationOn ? ledOnMaterial : ledOffMaterial;
            for (int i = 0; i < ventLedRenderers.Count; i++)
            {
                if (ventLedRenderers[i] != null) ventLedRenderers[i].sharedMaterial = mat;
            }
        }
    }

    private static bool ParseBool(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string v = value.Trim().ToLowerInvariant();
        return v == "on" || v == "true" || v == "1";
    }
}
