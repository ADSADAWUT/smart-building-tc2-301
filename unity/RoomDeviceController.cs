using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ควบคุมอุปกรณ์ในห้อง TC2-301 เชื่อมต่อกับ PostgreSQL Database
/// ใช้แสงจริง (Point Light) + พื้นผิวเรืองแสง (Emissive) โดยไม่มีกล่องออร่าโปร่งใสซ้อนให้ดูรกตา
/// </summary>
public class RoomDeviceController : MonoBehaviour
{
    [Serializable]
    public class ACUnitVisual
    {
        public string unitName;
        public bool isOn = true;
        public Transform louverPivot;
        public MeshRenderer statusLed;
        public MeshRenderer coolStripRenderer;
        public Light acGlowLight;
        public float maxGlowIntensity = 2.0f;

        [HideInInspector] public float animBlend = 1f;
    }

    [Serializable]
    public class LightZoneVisual
    {
        public string zoneName;
        public bool isOn = true;
        public List<MeshRenderer> blockRenderers = new List<MeshRenderer>();
        public List<Light> zoneLights = new List<Light>();
        public float maxLightIntensity = 2.1f;

        [HideInInspector] public float animBlend = 1f;
    }

    [Header("Air Conditioners (Synced with PostgreSQL ac_units)")]
    public List<ACUnitVisual> acUnits = new List<ACUnitVisual>();

    [Header("Ceiling Light Zones (Synced with PostgreSQL light_units)")]
    public List<LightZoneVisual> lightZones = new List<LightZoneVisual>();

    [Header("Ventilation")]
    public bool ventilationOn = false;
    public List<Transform> ventFanRotors = new List<Transform>();
    public List<MeshRenderer> ventLedRenderers = new List<MeshRenderer>();

    [Header("Shared Materials")]
    public Material lightBlockOnMaterial;
    public Material lightBlockOffMaterial;
    public Material ledOnMaterial;
    public Material ledOffMaterial;
    public Material acCoolStripOnMaterial;
    public Material acCoolStripOffMaterial;

    void Start()
    {
        for (int i = 0; i < acUnits.Count; i++)
        {
            acUnits[i].animBlend = acUnits[i].isOn ? 1f : 0f;
            ApplySingleACMaterials(acUnits[i]);
        }

        for (int z = 0; z < lightZones.Count; z++)
        {
            lightZones[z].animBlend = lightZones[z].isOn ? 1f : 0f;
            ApplySingleLightZoneMaterials(lightZones[z]);
        }

        ApplyVentilationState();
    }

    void Update()
    {
        AnimateACUnits();
        AnimateLightZones();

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

    private void AnimateACUnits()
    {
        float time = Time.time;

        for (int i = 0; i < acUnits.Count; i++)
        {
            ACUnitVisual ac = acUnits[i];
            float target = ac.isOn ? 1f : 0f;
            ac.animBlend = Mathf.MoveTowards(ac.animBlend, target, 4.5f * Time.deltaTime);

            if (ac.louverPivot != null)
            {
                float flapAngle = Mathf.Lerp(0f, -38f, ac.animBlend);
                ac.louverPivot.localRotation = Quaternion.Euler(0f, 0f, flapAngle);
            }

            if (ac.acGlowLight != null)
            {
                bool active = ac.animBlend > 0.01f;
                ac.acGlowLight.enabled = active;
                if (active)
                {
                    float pulse = 1f + 0.12f * Mathf.Sin(time * 2.6f + i * 0.8f);
                    ac.acGlowLight.intensity = ac.maxGlowIntensity * ac.animBlend * pulse;
                }
            }
        }
    }

    private void AnimateLightZones()
    {
        for (int z = 0; z < lightZones.Count; z++)
        {
            LightZoneVisual zone = lightZones[z];
            float target = zone.isOn ? 1f : 0f;
            zone.animBlend = Mathf.MoveTowards(zone.animBlend, target, 5.5f * Time.deltaTime);

            bool active = zone.animBlend > 0.01f;
            for (int l = 0; l < zone.zoneLights.Count; l++)
            {
                Light pl = zone.zoneLights[l];
                if (pl == null) continue;
                pl.enabled = active;
                if (active)
                {
                    pl.intensity = zone.maxLightIntensity * zone.animBlend;
                }
            }
        }
    }

    private void ApplySingleACMaterials(ACUnitVisual ac)
    {
        if (ledOnMaterial != null && ledOffMaterial != null && ac.statusLed != null)
        {
            ac.statusLed.sharedMaterial = ac.isOn ? ledOnMaterial : ledOffMaterial;
        }
        if (acCoolStripOnMaterial != null && acCoolStripOffMaterial != null && ac.coolStripRenderer != null)
        {
            ac.coolStripRenderer.sharedMaterial = ac.isOn ? acCoolStripOnMaterial : acCoolStripOffMaterial;
        }
        if (ac.acGlowLight != null)
        {
            ac.acGlowLight.enabled = ac.isOn;
        }
    }

    private void ApplySingleLightZoneMaterials(LightZoneVisual zone)
    {
        if (lightBlockOnMaterial != null && lightBlockOffMaterial != null)
        {
            Material blockMat = zone.isOn ? lightBlockOnMaterial : lightBlockOffMaterial;
            for (int i = 0; i < zone.blockRenderers.Count; i++)
            {
                if (zone.blockRenderers[i] != null)
                {
                    zone.blockRenderers[i].sharedMaterial = blockMat;
                }
            }
        }

        for (int l = 0; l < zone.zoneLights.Count; l++)
        {
            if (zone.zoneLights[l] != null)
            {
                zone.zoneLights[l].enabled = zone.isOn;
                zone.zoneLights[l].intensity = zone.isOn ? zone.maxLightIntensity : 0f;
            }
        }
    }

    private void SetACUnitState(int idx, bool nextState)
    {
        if (idx < 0 || idx >= acUnits.Count) return;
        acUnits[idx].isOn = nextState;
        ApplySingleACMaterials(acUnits[idx]);
    }

    private void SetLightZoneState(int idx, bool nextState)
    {
        if (idx < 0 || idx >= lightZones.Count) return;
        lightZones[idx].isOn = nextState;
        ApplySingleLightZoneMaterials(lightZones[idx]);
    }

    // ==================== WebGL Bridge: Air Conditioners ====================

    public void SyncACMask(string mask)
    {
        if (string.IsNullOrEmpty(mask)) return;
        string[] parts = mask.Split(',');
        for (int i = 0; i < acUnits.Count && i < parts.Length; i++)
        {
            SetACUnitState(i, ParseBool(parts[i]));
        }
    }

    public void SetSingleAC(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;
        string[] parts = payload.Split(':');
        if (parts.Length < 2) return;

        if (int.TryParse(parts[0].Trim(), out int id))
        {
            SetACUnitState(id - 1, ParseBool(parts[1]));
        }
    }

    public void SetAC(string state)
    {
        bool nextState = ParseBool(state);
        for (int i = 0; i < acUnits.Count; i++)
        {
            SetACUnitState(i, nextState);
        }
    }

    // ==================== WebGL Bridge: Ceiling Lights ====================

    public void SyncLightMask(string mask)
    {
        if (string.IsNullOrEmpty(mask)) return;
        string[] parts = mask.Split(',');
        for (int i = 0; i < lightZones.Count && i < parts.Length; i++)
        {
            SetLightZoneState(i, ParseBool(parts[i]));
        }
    }

    public void SetSingleLightZone(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;
        string[] parts = payload.Split(':');
        if (parts.Length < 2) return;

        if (int.TryParse(parts[0].Trim(), out int id))
        {
            SetLightZoneState(id - 1, ParseBool(parts[1]));
        }
    }

    public void SetLighting(string state)
    {
        bool nextState = ParseBool(state);
        for (int i = 0; i < lightZones.Count; i++)
        {
            SetLightZoneState(i, nextState);
        }
    }

    // ==================== WebGL Bridge: Ventilation & Camera ====================

    public void SetVentilation(string state)
    {
        ventilationOn = ParseBool(state);
        ApplyVentilationState();
    }

    public void ResetCamera(string unused)
    {
        if (Camera.main != null)
        {
            RoomCameraController camCtrl = Camera.main.GetComponent<RoomCameraController>();
            if (camCtrl != null) camCtrl.ResetView();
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
