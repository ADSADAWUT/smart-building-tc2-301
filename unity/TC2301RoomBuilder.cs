#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// สร้างโมเดลห้อง TC2-301 อัตโนมัติ (ตัดกล่องออร่าโปร่งใสออกทั้งหมด ใช้แสงจริง Point Light + พื้นผิวเรืองแสงแทน)
/// แบ่งแผ่นพื้น/เพดาน/ผนังตามช่วงเสา เพื่อให้ URP แสดงผลแสงจริงของแอร์ทั้ง 4 ตัวและหลอดไฟทั้ง 6 โซนครบทุกดวงไม่ถูกจำกัด
/// เมนู Unity: Tools -> Smart Building -> Build Room TC2-301
/// </summary>
public static class TC2301RoomBuilder
{
    private const float RoomWidth = 10.0f;   // X: -5.0 ถึง +5.0
    private const float RoomLength = 22.4f;  // Z: -11.2 ถึง +11.2
    private const float RoomHeight = 3.5f;   // Y: 0 ถึง 3.5
    private const float WallThickness = 0.16f;
    private const string MatFolder = "Assets/TC2301_Materials";

    [MenuItem("Tools/Smart Building/Build Room TC2-301")]
    public static void BuildRoom()
    {
        EnsureMaterialFolder();

        GameObject oldRoom = GameObject.Find("TC2_301_Room");
        if (oldRoom != null)
        {
            Undo.DestroyObjectImmediate(oldRoom);
        }

        GameObject oldCube = GameObject.Find("Cube");
        if (oldCube != null && oldCube.transform.parent == null)
        {
            oldCube.SetActive(false);
        }

        // Materials พื้นฐาน
        Material fadeTemplateMat = GetOrCreateTransparentMaterial("Fade_Template", new Color(1f, 1f, 1f, 0.5f));
        Material floorMat = GetOrCreateMaterial("Floor_Tile", new Color(0.91f, 0.88f, 0.82f), 0.72f, 0.05f);
        Material groutMat = GetOrCreateMaterial("Floor_Grout", new Color(0.82f, 0.79f, 0.73f), 0.3f, 0f);
        Material baseboardMat = GetOrCreateMaterial("Baseboard", new Color(0.75f, 0.69f, 0.58f), 0.4f, 0f);
        Material wallYellowMat = GetOrCreateMaterial("Wall_Yellow", new Color(0.91f, 0.83f, 0.53f), 0.25f, 0f);
        Material columnMat = GetOrCreateMaterial("Column_Cream", new Color(0.94f, 0.91f, 0.82f), 0.25f, 0f);
        Material ceilingTealMat = GetOrCreateMaterial("Ceiling_Teal", new Color(0.50f, 0.65f, 0.68f), 0.3f, 0f);
        Material whitePlasticMat = GetOrCreateMaterial("White_Plastic", new Color(0.95f, 0.96f, 0.97f), 0.6f, 0.05f);
        Material darkGrillMat = GetOrCreateMaterial("Dark_Grill", new Color(0.16f, 0.18f, 0.20f), 0.35f, 0.2f);
        Material woodTableMat = GetOrCreateMaterial("Wood_Oak", new Color(0.78f, 0.53f, 0.28f), 0.55f, 0.02f);
        Material tableLegMat = GetOrCreateMaterial("Metal_DarkGrey", new Color(0.22f, 0.24f, 0.27f), 0.5f, 0.6f);
        Material chairOrangeMat = GetOrCreateMaterial("Chair_Orange", new Color(0.94f, 0.36f, 0.14f), 0.55f, 0.05f);
        Material aluminumMat = GetOrCreateMaterial("Aluminum_Silver", new Color(0.76f, 0.79f, 0.82f), 0.65f, 0.7f);
        Material curtainLightMat = GetOrCreateMaterial("Curtain_LimeGreen", new Color(0.58f, 0.71f, 0.40f), 0.15f, 0f);
        Material curtainDarkMat = GetOrCreateMaterial("Curtain_DarkGreen", new Color(0.22f, 0.54f, 0.21f), 0.15f, 0f);
        Material chalkboardMat = GetOrCreateMaterial("Board_Dark", new Color(0.12f, 0.15f, 0.17f), 0.4f, 0.05f);
        Material whiteboardMat = GetOrCreateMaterial("Board_White", new Color(0.96f, 0.97f, 0.98f), 0.75f, 0.05f);
        Material boardFrameMat = GetOrCreateMaterial("Board_WoodFrame", new Color(0.42f, 0.29f, 0.18f), 0.4f, 0.05f);
        Material glassMat = GetOrCreateTransparentMaterial("Glass_Door", new Color(0.72f, 0.86f, 0.94f, 0.34f));

        // Materials เรืองแสงบนตัวบล็อกไฟ และช่องแอร์ (ไม่มีกล่องออร่าครอบด้านนอก)
        Material lightBlockOnMat = GetOrCreateEmissiveMaterial(
            "Light_Block_On",
            new Color(1.0f, 0.99f, 0.94f),
            new Color(1.0f, 0.96f, 0.84f) * 3.2f
        );
        Material lightBlockOffMat = GetOrCreateMaterial("Light_Block_Off", new Color(0.30f, 0.33f, 0.36f), 0.35f, 0.05f);

        Material ledOnMat = GetOrCreateEmissiveMaterial("LED_Green_On", new Color(0.15f, 0.95f, 0.35f), new Color(0.15f, 0.95f, 0.35f) * 2.6f);
        Material ledOffMat = GetOrCreateMaterial("LED_Off", new Color(0.2f, 0.22f, 0.24f), 0.3f, 0f);

        Material acStripOnMat = GetOrCreateEmissiveMaterial(
            "AC_CoolStrip_On",
            new Color(0.20f, 0.90f, 1.0f),
            new Color(0.10f, 0.85f, 1.0f) * 2.8f
        );

        // Root Object
        GameObject root = new GameObject("TC2_301_Room");
        Undo.RegisterCreatedObjectUndo(root, "Build Room TC2-301");
        RoomDeviceController deviceCtrl = root.AddComponent<RoomDeviceController>();
        deviceCtrl.lightBlockOnMaterial = lightBlockOnMat;
        deviceCtrl.lightBlockOffMaterial = lightBlockOffMat;
        deviceCtrl.ledOnMaterial = ledOnMat;
        deviceCtrl.ledOffMaterial = ledOffMat;
        deviceCtrl.acCoolStripOnMaterial = acStripOnMat;
        deviceCtrl.acCoolStripOffMaterial = darkGrillMat;

        float halfW = RoomWidth * 0.5f;   // 5.0
        float halfL = RoomLength * 0.5f;  // 11.2
        float bayLen = RoomLength / 6f;   // 3.7333m ต่อ 1 ช่วงเสา

        float[] pillarZ = { -7.4667f, -3.7333f, 0f, 3.7333f, 7.4667f };
        float[] bayCenterZ = { -9.3333f, -5.60f, -1.8667f, 1.8667f, 5.60f, 9.3333f };

        // ==================== 1. พื้นห้อง (แบ่ง 6 ช่วงเพื่อให้รับแสงไฟครบทุกดวงใน URP) ====================
        GameObject floorGroup = CreateGroup("Floor", root.transform, Vector3.zero);
        for (int b = 0; b < bayCenterZ.Length; b++)
        {
            CreateBox($"Floor_Bay_{b + 1}", floorGroup.transform, new Vector3(0f, -0.05f, bayCenterZ[b]), new Vector3(RoomWidth, 0.1f, bayLen), floorMat);
        }

        for (int x = -4; x <= 4; x++)
        {
            CreateBox($"TileLine_X_{x}", floorGroup.transform, new Vector3(x, 0.002f, 0f), new Vector3(0.015f, 0.002f, RoomLength), groutMat);
        }
        for (int z = -10; z <= 10; z++)
        {
            CreateBox($"TileLine_Z_{z}", floorGroup.transform, new Vector3(0f, 0.002f, z), new Vector3(RoomWidth, 0.002f, 0.015f), groutMat);
        }

        // ==================== 2. ฝ้าเพดาน + บล็อกหลอดไฟเรืองแสงสะอาดตา (ไม่มีกล่อง Aura_Beam ซ้อน) ====================
        GameObject ceilingGroup = CreateOneWayGroup("Ceiling", root.transform, new Vector3(0f, RoomHeight, 0f), Vector3.down, fadeTemplateMat);
        for (int b = 0; b < bayCenterZ.Length; b++)
        {
            CreateBox($"Ceiling_Bay_{b + 1}", ceilingGroup.transform, new Vector3(0f, 0.05f, bayCenterZ[b]), new Vector3(RoomWidth, 0.1f, bayLen), ceilingTealMat);
        }
        CreateBox("Ceiling_Conduit_Main", ceilingGroup.transform, new Vector3(-0.35f, -0.05f, 0f), new Vector3(0.26f, 0.07f, RoomLength - 0.4f), whitePlasticMat);

        GameObject lightsHolder = CreateGroup("Room_PointLights", root.transform, Vector3.zero);
        float[] lightColsX = { -3.1f, 0.25f, 3.2f };

        for (int zIdx = 0; zIdx < bayCenterZ.Length; zIdx++)
        {
            float rowZ = bayCenterZ[zIdx];
            var zoneBinding = new RoomDeviceController.LightZoneVisual
            {
                zoneName = $"LightZone_{zIdx + 1}",
                isOn = true,
                maxLightIntensity = 2.1f
            };

            for (int cIdx = 0; cIdx < lightColsX.Length; cIdx++)
            {
                BuildCleanCeilingLight(
                    ceilingGroup.transform,
                    $"LightFixture_Z{zIdx + 1}_C{cIdx + 1}",
                    new Vector3(lightColsX[cIdx], 0f, rowZ),
                    whitePlasticMat,
                    lightBlockOnMat,
                    zoneBinding
                );
            }

            // ใช้ Point Light จริงของ Unity กระจายแสงนุ่มนวลบนเพดานและส่องสว่างลงบนโต๊ะ
            GameObject lObj = new GameObject($"Zone{zIdx + 1}_Light");
            lObj.transform.SetParent(lightsHolder.transform, false);
            lObj.transform.localPosition = new Vector3(0f, 3.22f, rowZ);
            Light pl = lObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.97f, 0.90f);
            pl.range = 8.8f;
            pl.intensity = zoneBinding.maxLightIntensity;
            pl.shadows = LightShadows.None;
            zoneBinding.zoneLights.Add(pl);

            deviceCtrl.lightZones.Add(zoneBinding);
        }

        // ==================== 3. ผนังหน้าห้องฝั่งซ้าย - กระดานหน้าห้อง (Z = -11.2) ====================
        GameObject frontWall = CreateOneWayGroup("Wall_Front_Board", root.transform, new Vector3(0f, RoomHeight * 0.5f, -halfL), Vector3.forward, fadeTemplateMat);
        CreateBox("Wall_Panel", frontWall.transform, new Vector3(0f, 0f, -WallThickness * 0.5f), new Vector3(RoomWidth, RoomHeight, WallThickness), wallYellowMat);
        CreateBox("Baseboard", frontWall.transform, new Vector3(0f, -RoomHeight * 0.5f + 0.06f, 0.01f), new Vector3(RoomWidth, 0.12f, 0.03f), baseboardMat);
        CreateBox("Pillar_FL", frontWall.transform, new Vector3(-halfW + 0.18f, 0f, 0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);
        CreateBox("Pillar_FR", frontWall.transform, new Vector3( halfW - 0.18f, 0f, 0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);

        CreateBox("Board_Frame", frontWall.transform, new Vector3(0f, 0.15f, 0.03f), new Vector3(6.8f, 1.45f, 0.05f), boardFrameMat);
        CreateBox("Board_Center_Dark", frontWall.transform, new Vector3(0f, 0.15f, 0.06f), new Vector3(3.4f, 1.32f, 0.02f), chalkboardMat);
        CreateBox("Board_Left_White", frontWall.transform, new Vector3(-2.5f, 0.15f, 0.06f), new Vector3(1.55f, 1.32f, 0.02f), whiteboardMat);
        CreateBox("Board_Right_White", frontWall.transform, new Vector3( 2.5f, 0.15f, 0.06f), new Vector3(1.55f, 1.32f, 0.02f), whiteboardMat);
        CreateBox("Board_Tray", frontWall.transform, new Vector3(0f, -0.56f, 0.09f), new Vector3(6.8f, 0.04f, 0.10f), aluminumMat);

        // ==================== 4. ผนังหลังห้องฝั่งขวา (Z = +11.2) ====================
        GameObject backWall = CreateOneWayGroup("Wall_Back_Right", root.transform, new Vector3(0f, RoomHeight * 0.5f, halfL), Vector3.back, fadeTemplateMat);
        CreateBox("Wall_Panel", backWall.transform, new Vector3(0f, 0f, WallThickness * 0.5f), new Vector3(RoomWidth, RoomHeight, WallThickness), wallYellowMat);
        CreateBox("Baseboard", backWall.transform, new Vector3(0f, -RoomHeight * 0.5f + 0.06f, -0.01f), new Vector3(RoomWidth, 0.12f, 0.03f), baseboardMat);
        CreateBox("Pillar_BL", backWall.transform, new Vector3(-halfW + 0.18f, 0f, -0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);
        CreateBox("Pillar_BR", backWall.transform, new Vector3( halfW - 0.18f, 0f, -0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);

        CreateBox("Speaker_L", backWall.transform, new Vector3(-4.45f, 1.25f, -0.14f), new Vector3(0.24f, 0.36f, 0.22f), darkGrillMat);
        CreateBox("Speaker_R", backWall.transform, new Vector3( 4.45f, 1.25f, -0.14f), new Vector3(0.24f, 0.36f, 0.22f), darkGrillMat);

        // ==================== 5. ผนังฝั่งผ้าม่าน + แอร์ 4 ตัวตรงกลางเสา (ไม่มีกล่อง AC_Aura ซ้อน ใช้แสงไฟสีฟ้าจริงแทน) ====================
        GameObject westWall = CreateOneWayGroup("Wall_West_CurtainsAndAC", root.transform, new Vector3(-halfW, RoomHeight * 0.5f, 0f), Vector3.right, fadeTemplateMat);
        for (int b = 0; b < bayCenterZ.Length; b++)
        {
            CreateBox($"Wall_Bay_{b + 1}", westWall.transform, new Vector3(-WallThickness * 0.5f, 0f, bayCenterZ[b]), new Vector3(WallThickness, RoomHeight, bayLen), wallYellowMat);
        }
        CreateBox("Baseboard", westWall.transform, new Vector3(0.01f, -RoomHeight * 0.5f + 0.06f, 0f), new Vector3(0.03f, 0.12f, RoomLength), baseboardMat);

        for (int i = 0; i < pillarZ.Length; i++)
        {
            CreateBox($"Pillar_W_{i + 1}", westWall.transform, new Vector3(0.06f, 0f, pillarZ[i]), new Vector3(0.16f, RoomHeight, 0.34f), columnMat);
        }

        for (int i = 0; i < bayCenterZ.Length; i++)
        {
            BuildCurtainSet(westWall.transform, $"Curtain_W_{i + 1}", new Vector3(0.07f, -0.18f, bayCenterZ[i]), 2.75f, 1.52f, curtainLightMat, curtainDarkMat, aluminumMat);
        }

        float[] acCenteredInBaysZ = { bayCenterZ[1], bayCenterZ[2], bayCenterZ[3], bayCenterZ[4] };
        for (int i = 0; i < acCenteredInBaysZ.Length; i++)
        {
            BuildCleanWallAC(
                westWall.transform,
                $"AC_{i + 1}",
                new Vector3(0.16f, 1.22f, acCenteredInBaysZ[i]),
                Quaternion.identity,
                whitePlasticMat,
                darkGrillMat,
                ledOnMat,
                acStripOnMat,
                deviceCtrl
            );
        }

        BuildVentilationUnit(westWall.transform, "Vent_1", new Vector3(0.08f, 1.20f, bayCenterZ[0]), Quaternion.Euler(0f, 90f, 0f), whitePlasticMat, darkGrillMat, ledOffMat, deviceCtrl);
        BuildVentilationUnit(westWall.transform, "Vent_2", new Vector3(0.08f, 1.20f, bayCenterZ[5]), Quaternion.Euler(0f, 90f, 0f), whitePlasticMat, darkGrillMat, ledOffMat, deviceCtrl);

        // ==================== 6. ผนังฝั่งทางเดิน + ประตูกระจกทางเข้า (X = +5.0) ====================
        GameObject eastWall = CreateOneWayGroup("Wall_East_Entrance", root.transform, new Vector3(halfW, RoomHeight * 0.5f, 0f), Vector3.left, fadeTemplateMat);
        CreateBox("Wall_MainSection", eastWall.transform, new Vector3(WallThickness * 0.5f, 0f, -1.65f), new Vector3(WallThickness, RoomHeight, 19.1f), wallYellowMat);
        CreateBox("Wall_CornerSection", eastWall.transform, new Vector3(WallThickness * 0.5f, 0f, 10.55f), new Vector3(WallThickness, RoomHeight, 1.3f), wallYellowMat);
        CreateBox("Wall_AboveDoor", eastWall.transform, new Vector3(WallThickness * 0.5f, 1.20f, 8.9f), new Vector3(WallThickness, 1.1f, 2.0f), wallYellowMat);
        CreateBox("Baseboard_Main", eastWall.transform, new Vector3(-0.01f, -RoomHeight * 0.5f + 0.06f, -1.65f), new Vector3(0.03f, 0.12f, 19.1f), baseboardMat);

        for (int i = 0; i < pillarZ.Length; i++)
        {
            CreateBox($"Pillar_E_{i + 1}", eastWall.transform, new Vector3(-0.06f, 0f, pillarZ[i]), new Vector3(0.16f, RoomHeight, 0.34f), columnMat);
        }

        BuildDoubleGlassDoor(eastWall.transform, new Vector3(0f, -0.55f, 8.9f), Quaternion.Euler(0f, 90f, 0f), aluminumMat, glassMat);

        // ==================== 7. โต๊ะอาจารย์ + โต๊ะนักศึกษา ====================
        GameObject furnitureGroup = CreateGroup("Furniture_Clean", root.transform, Vector3.zero);

        GameObject teacherArea = CreateGroup("Teacher_Desk_Area", furnitureGroup.transform, new Vector3(1.15f, 0f, -8.65f));
        teacherArea.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        BuildSingleTable(teacherArea.transform, "Teacher_LongDesk", Vector3.zero, 3.3f, 0.86f, woodTableMat, tableLegMat);
        BuildChair(teacherArea.transform, "Teacher_Chair", new Vector3(0f, 0f, 0.72f), Quaternion.Euler(0f, 180f, 0f), darkGrillMat, aluminumMat);

        float[] upperRowZ = { -5.2f, -3.1f, -1.0f, 1.1f, 3.2f, 6.4f, 8.5f };
        for (int i = 0; i < upperRowZ.Length; i++)
        {
            BuildLengthwiseTableCluster(
                furnitureGroup.transform,
                $"TableCluster_Upper_{i + 1}",
                new Vector3(-1.75f, 0f, upperRowZ[i]),
                woodTableMat,
                tableLegMat,
                chairOrangeMat,
                aluminumMat
            );
        }

        float[] lowerRowZ = { -5.2f, -3.1f, -1.0f, 1.1f, 3.2f, 6.4f };
        for (int i = 0; i < lowerRowZ.Length; i++)
        {
            BuildLengthwiseTableCluster(
                furnitureGroup.transform,
                $"TableCluster_Lower_{i + 1}",
                new Vector3(1.85f, 0f, lowerRowZ[i]),
                woodTableMat,
                tableLegMat,
                chairOrangeMat,
                aluminumMat
            );
        }

        OneWayWall[] walls = root.GetComponentsInChildren<OneWayWall>(true);
        for (int i = 0; i < walls.Length; i++)
        {
            walls[i].roomRoot = root.transform;
            walls[i].CacheRenderers();
        }

        SetupCameraAndLighting();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        SceneView.RepaintAll();

        Debug.Log("✅ สร้างห้อง TC2-301 เรียบร้อย! (แก้ไข One-Way Visibility ทุกด้าน + ลบกล่องออร่าออก ใช้แสงจริงแทน + ซูมเมาส์ไวขึ้น)");
    }

    private static void BuildCleanCeilingLight(
        Transform parent,
        string name,
        Vector3 localPos,
        Material frameMat,
        Material blockOnMat,
        RoomDeviceController.LightZoneVisual zoneBinding)
    {
        GameObject fixture = CreateGroup(name, parent, localPos);

        // ขอบฐานโคมไฟแนบเพดาน
        CreateBox("Ceiling_Rim", fixture.transform, new Vector3(0f, -0.015f, 0f), new Vector3(0.42f, 0.03f, 1.32f), frameMat);

        // บล็อกไฟเรืองแสง (ไม่มีกล่อง Aura_Beam ซ้อนให้ดูแปลกตา)
        GameObject glowBlock = CreateBox("Light_Block", fixture.transform, new Vector3(0f, -0.055f, 0f), new Vector3(0.35f, 0.06f, 1.25f), blockOnMat);
        zoneBinding.blockRenderers.Add(glowBlock.GetComponent<MeshRenderer>());
    }

    private static void BuildCleanWallAC(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        Material bodyMat,
        Material grillMat,
        Material ledMat,
        Material coolStripOnMat,
        RoomDeviceController ctrl)
    {
        GameObject ac = CreateGroup(name, parent, localPos);
        ac.transform.localRotation = localRot;

        CreateBox("AC_Body", ac.transform, Vector3.zero, new Vector3(0.32f, 0.34f, 1.48f), bodyMat);
        CreateBox("AC_FrontBevel", ac.transform, new Vector3(0.14f, 0.03f, 0f), new Vector3(0.06f, 0.24f, 1.44f), bodyMat);
        CreateBox("AC_VentSlot", ac.transform, new Vector3(0.13f, -0.12f, 0f), new Vector3(0.07f, 0.06f, 1.36f), grillMat);

        // แถบไฟไอเย็นเรืองแสงเรียบอยู่ในช่องแอร์ (แทนกล่องสี่เหลี่ยมโปร่งใสรอบแอร์)
        GameObject coolStrip = CreateBox("Cool_GlowStrip", ac.transform, new Vector3(0.162f, -0.115f, 0f), new Vector3(0.012f, 0.022f, 1.30f), coolStripOnMat);

        GameObject louverPivot = CreateGroup("Louver_Pivot", ac.transform, new Vector3(0.16f, -0.13f, 0f));
        CreateBox("Louver_Flap", louverPivot.transform, new Vector3(0.02f, -0.01f, 0f), new Vector3(0.05f, 0.015f, 1.34f), bodyMat);

        GameObject led = CreateBox("Status_LED", ac.transform, new Vector3(0.175f, 0.02f, 0.56f), new Vector3(0.015f, 0.025f, 0.06f), ledMat);

        // แสงสีฟ้าจริง (Unity Point Light) ส่องรัศมีนุ่มนวลบนผนังรอบตัวแอร์เมื่อเปิด
        GameObject glowLightObj = new GameObject("AC_GlowLight");
        glowLightObj.transform.SetParent(ac.transform, false);
        glowLightObj.transform.localPosition = new Vector3(0.38f, -0.04f, 0f);
        Light glowLight = glowLightObj.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(0.12f, 0.85f, 1.0f);
        glowLight.range = 3.0f;
        glowLight.intensity = 2.0f;
        glowLight.shadows = LightShadows.None;

        ctrl.acUnits.Add(new RoomDeviceController.ACUnitVisual
        {
            unitName = name,
            isOn = true,
            louverPivot = louverPivot.transform,
            statusLed = led.GetComponent<MeshRenderer>(),
            coolStripRenderer = coolStrip.GetComponent<MeshRenderer>(),
            acGlowLight = glowLight,
            maxGlowIntensity = 2.0f
        });
    }

    private static void BuildVentilationUnit(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        Material bodyMat,
        Material bladeMat,
        Material ledMat,
        RoomDeviceController ctrl)
    {
        GameObject vent = CreateGroup(name, parent, localPos);
        vent.transform.localRotation = localRot;

        CreateBox("Vent_Housing", vent.transform, Vector3.zero, new Vector3(0.44f, 0.28f, 0.14f), bodyMat);
        CreateBox("Vent_Aperture", vent.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0.22f, 0.22f, 0.03f), bladeMat);

        GameObject rotor = CreateGroup("Fan_Rotor", vent.transform, new Vector3(0f, 0f, 0.08f));
        CreateBox("Blade_1", rotor.transform, Vector3.zero, new Vector3(0.19f, 0.038f, 0.015f), bodyMat);
        CreateBox("Blade_2", rotor.transform, Vector3.zero, new Vector3(0.038f, 0.19f, 0.015f), bodyMat);
        ctrl.ventFanRotors.Add(rotor.transform);

        GameObject led = CreateBox("Status_LED", vent.transform, new Vector3(0.16f, 0.10f, 0.075f), new Vector3(0.03f, 0.02f, 0.015f), ledMat);
        ctrl.ventLedRenderers.Add(led.GetComponent<MeshRenderer>());
    }

    private static void BuildCurtainSet(
        Transform parent,
        string name,
        Vector3 localPos,
        float width,
        float height,
        Material lightGreenMat,
        Material darkGreenMat,
        Material rodMat)
    {
        GameObject group = CreateGroup(name, parent, localPos);
        CreateBox("Curtain_Rod", group.transform, new Vector3(0.02f, height * 0.5f + 0.05f, 0f), new Vector3(0.04f, 0.035f, width + 0.2f), rodMat);

        int pleats = 9;
        float pleatWidth = width / pleats;
        for (int i = 0; i < pleats; i++)
        {
            float zOffset = -width * 0.5f + pleatWidth * (i + 0.5f);
            float depthWave = (i % 2 == 0) ? 0.015f : -0.015f;

            CreateBox($"Pleat_Body_{i}", group.transform, new Vector3(depthWave, 0.05f, zOffset), new Vector3(0.05f, height - 0.1f, pleatWidth * 0.94f), lightGreenMat);
            CreateBox($"Pleat_Stripe1_{i}", group.transform, new Vector3(depthWave + 0.005f, -height * 0.5f + 0.34f, zOffset), new Vector3(0.055f, 0.14f, pleatWidth * 0.94f), darkGreenMat);
            CreateBox($"Pleat_Stripe2_{i}", group.transform, new Vector3(depthWave + 0.005f, -height * 0.5f + 0.12f, zOffset), new Vector3(0.055f, 0.09f, pleatWidth * 0.94f), darkGreenMat);
        }
    }

    private static void BuildDoubleGlassDoor(Transform parent, Vector3 localPos, Quaternion localRot, Material frameMat, Material glassMat)
    {
        GameObject door = CreateGroup("Entrance_GlassDoor", parent, localPos);
        door.transform.localRotation = localRot;

        float doorW = 2.0f;
        float doorH = 2.4f;

        CreateBox("Frame_Top", door.transform, new Vector3(0f, doorH * 0.5f - 0.04f, 0f), new Vector3(doorW, 0.08f, 0.16f), frameMat);
        CreateBox("Frame_Left", door.transform, new Vector3(-doorW * 0.5f + 0.04f, 0f, 0f), new Vector3(0.08f, doorH, 0.16f), frameMat);
        CreateBox("Frame_Right", door.transform, new Vector3(doorW * 0.5f - 0.04f, 0f, 0f), new Vector3(0.08f, doorH, 0.16f), frameMat);
        CreateBox("Frame_CenterMullion", door.transform, Vector3.zero, new Vector3(0.07f, doorH, 0.09f), frameMat);
        CreateBox("Frame_MidRail", door.transform, new Vector3(0f, -0.15f, 0f), new Vector3(doorW - 0.1f, 0.07f, 0.08f), frameMat);

        CreateBox("Glass_Left", door.transform, new Vector3(-0.48f, 0f, 0f), new Vector3(0.88f, doorH - 0.14f, 0.025f), glassMat);
        CreateBox("Glass_Right", door.transform, new Vector3(0.48f, 0f, 0f), new Vector3(0.88f, doorH - 0.14f, 0.025f), glassMat);

        CreateBox("Handle_L", door.transform, new Vector3(-0.10f, -0.05f, -0.07f), new Vector3(0.025f, 0.28f, 0.04f), frameMat);
        CreateBox("Handle_R", door.transform, new Vector3( 0.10f, -0.05f, -0.07f), new Vector3(0.025f, 0.28f, 0.04f), frameMat);
    }

    private static void BuildLengthwiseTableCluster(
        Transform parent,
        string name,
        Vector3 pos,
        Material woodMat,
        Material legMat,
        Material chairMat,
        Material metalMat)
    {
        GameObject cluster = CreateGroup(name, parent, pos);
        cluster.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        BuildSingleTable(cluster.transform, "Table_A", new Vector3(0f, 0f,  0.38f), 2.1f, 0.72f, woodMat, legMat);
        BuildSingleTable(cluster.transform, "Table_B", new Vector3(0f, 0f, -0.38f), 2.1f, 0.72f, woodMat, legMat);

        BuildChair(cluster.transform, "Chair_1", new Vector3(-0.55f, 0f,  0.96f), Quaternion.Euler(0f, 180f, 0f), chairMat, metalMat);
        BuildChair(cluster.transform, "Chair_2", new Vector3( 0.55f, 0f,  0.96f), Quaternion.Euler(0f, 180f, 0f), chairMat, metalMat);
        BuildChair(cluster.transform, "Chair_3", new Vector3(-0.55f, 0f, -0.96f), Quaternion.identity, chairMat, metalMat);
        BuildChair(cluster.transform, "Chair_4", new Vector3( 0.55f, 0f, -0.96f), Quaternion.identity, chairMat, metalMat);
    }

    private static void BuildSingleTable(Transform parent, string name, Vector3 pos, float width, float depth, Material topMat, Material legMat)
    {
        GameObject table = CreateGroup(name, parent, pos);
        float height = 0.75f;

        CreateBox("TableTop", table.transform, new Vector3(0f, height - 0.02f, 0f), new Vector3(width, 0.04f, depth), topMat);
        CreateBox("ModestyPanel", table.transform, new Vector3(0f, height - 0.23f, 0f), new Vector3(width - 0.12f, 0.36f, 0.025f), legMat);

        float legX = width * 0.5f - 0.05f;
        CreateBox("Leg_L", table.transform, new Vector3(-legX, (height - 0.04f) * 0.5f, 0f), new Vector3(0.05f, height - 0.04f, depth * 0.82f), legMat);
        CreateBox("Leg_R", table.transform, new Vector3( legX, (height - 0.04f) * 0.5f, 0f), new Vector3(0.05f, height - 0.04f, depth * 0.82f), legMat);
    }

    private static void BuildChair(Transform parent, string name, Vector3 pos, Quaternion rot, Material seatMat, Material legMat)
    {
        GameObject chair = CreateGroup(name, parent, pos);
        chair.transform.localRotation = rot;

        float seatY = 0.44f;
        CreateBox("Seat", chair.transform, new Vector3(0f, seatY, 0f), new Vector3(0.44f, 0.04f, 0.44f), seatMat);
        CreateBox("Backrest", chair.transform, new Vector3(0f, seatY + 0.22f, -0.20f), new Vector3(0.42f, 0.38f, 0.035f), seatMat);

        float lx = 0.18f;
        float lz = 0.18f;
        CreateBox("Leg_FL", chair.transform, new Vector3(-lx, seatY * 0.5f,  lz), new Vector3(0.028f, seatY, 0.028f), legMat);
        CreateBox("Leg_FR", chair.transform, new Vector3( lx, seatY * 0.5f,  lz), new Vector3(0.028f, seatY, 0.028f), legMat);
        CreateBox("Leg_BL", chair.transform, new Vector3(-lx, seatY * 0.5f, -lz), new Vector3(0.028f, seatY, 0.028f), legMat);
        CreateBox("Leg_BR", chair.transform, new Vector3( lx, seatY * 0.5f, -lz), new Vector3(0.028f, seatY, 0.028f), legMat);
    }

    private static void SetupCameraAndLighting()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            cam = camObj.AddComponent<Camera>();
        }

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 120f;

        RoomCameraController camCtrl = cam.GetComponent<RoomCameraController>();
        if (camCtrl == null)
        {
            camCtrl = cam.gameObject.AddComponent<RoomCameraController>();
        }
        camCtrl.target = new Vector3(0f, 1.1f, 0f);
        camCtrl.distance = 22.5f;
        camCtrl.yaw = -90f;
        camCtrl.pitch = 36f;
        camCtrl.minDistance = 1.8f;
        camCtrl.maxDistance = 36f;
        camCtrl.zoomSpeed = 2.8f;
        camCtrl.panLimitX = new Vector2(-5.5f, 5.5f);
        camCtrl.panLimitZ = new Vector2(-11.5f, 11.5f);
        camCtrl.ApplyTransformImmediate();

        Light dirLight = Object.FindFirstObjectByType<Light>();
        if (dirLight != null && dirLight.type == LightType.Directional)
        {
            dirLight.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            dirLight.color = new Color(0.95f, 0.96f, 1.0f);
            dirLight.intensity = 0.55f;
            dirLight.shadows = LightShadows.Soft;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.48f, 0.52f, 0.58f);
        RenderSettings.ambientEquatorColor = new Color(0.40f, 0.40f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.27f, 0.26f);
    }

    private static GameObject CreateGroup(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go;
    }

    private static GameObject CreateOneWayGroup(string name, Transform parent, Vector3 localPos, Vector3 fallbackNormal, Material fadeTemplate)
    {
        GameObject go = CreateGroup(name, parent, localPos);
        OneWayWall oww = go.AddComponent<OneWayWall>();
        oww.autoDetectInward = true;
        oww.manualInwardNormal = fallbackNormal;
        oww.transparentTemplate = fadeTemplate;
        return go;
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = scale;

        MeshRenderer mr = box.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
        }

        Collider col = box.GetComponent<Collider>();
        if (col != null)
        {
            Object.DestroyImmediate(col);
        }

        return box;
    }

    private static void EnsureMaterialFolder()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
        {
            AssetDatabase.CreateFolder("Assets", "TC2301_Materials");
        }
    }

    private static Shader GetLitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    private static Material GetOrCreateMaterial(string name, Color color, float smoothness, float metallic)
    {
        string path = $"{MatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(GetLitShader());
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Geometry;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateEmissiveMaterial(string name, Color baseColor, Color emissionColor)
    {
        Material mat = GetOrCreateMaterial(name, baseColor, 0.8f, 0f);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateTransparentMaterial(string name, Color color)
    {
        string path = $"{MatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(GetLitShader());
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
#endif
