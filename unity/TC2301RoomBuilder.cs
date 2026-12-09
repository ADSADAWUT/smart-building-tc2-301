#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// สร้างโมเดลห้อง TC2-301 อัตโนมัติในคลิกเดียว
/// เมนูด้านบนของ Unity: Tools -> Smart Building -> Build Room TC2-301
/// </summary>
public static class TC2301RoomBuilder
{
    private const float RoomWidth = 10f;   // X: -5 ถึง +5
    private const float RoomLength = 14f;  // Z: -7 ถึง +7
    private const float RoomHeight = 3.5f; // Y: 0 ถึง 3.5
    private const float WallThickness = 0.16f;
    private const string MatFolder = "Assets/TC2301_Materials";

    [MenuItem("Tools/Smart Building/Build Room TC2-301")]
    public static void BuildRoom()
    {
        EnsureMaterialFolder();

        // ลบห้องเก่าถ้าเคยกดสร้างไว้แล้ว
        GameObject oldRoom = GameObject.Find("TC2_301_Room");
        if (oldRoom != null)
        {
            Undo.DestroyObjectImmediate(oldRoom);
        }

        // ซ่อน Cube ทดสอบเก่าถ้ามีอยู่ใน Scene
        GameObject oldCube = GameObject.Find("Cube");
        if (oldCube != null && oldCube.transform.parent == null)
        {
            oldCube.SetActive(false);
        }

        // เตรียม Materials ตามโทนสีห้องจริง TC2-301
        Material floorMat = GetOrCreateMaterial("Floor_Tile", new Color(0.91f, 0.88f, 0.82f), 0.72f, 0.05f);
        Material baseboardMat = GetOrCreateMaterial("Baseboard", new Color(0.75f, 0.69f, 0.58f), 0.4f, 0f);
        Material wallYellowMat = GetOrCreateMaterial("Wall_Yellow", new Color(0.91f, 0.83f, 0.53f), 0.25f, 0f);
        Material columnMat = GetOrCreateMaterial("Column_Cream", new Color(0.94f, 0.91f, 0.82f), 0.25f, 0f);
        Material ceilingTealMat = GetOrCreateMaterial("Ceiling_Teal", new Color(0.50f, 0.65f, 0.68f), 0.3f, 0f);
        Material whitePlasticMat = GetOrCreateMaterial("White_Plastic", new Color(0.95f, 0.96f, 0.97f), 0.6f, 0.05f);
        Material darkGrillMat = GetOrCreateMaterial("Dark_Grill", new Color(0.16f, 0.18f, 0.20f), 0.35f, 0.2f);
        Material woodTableMat = GetOrCreateMaterial("Wood_Oak", new Color(0.78f, 0.53f, 0.28f), 0.55f, 0.02f);
        Material tableLegMat = GetOrCreateMaterial("Metal_DarkGrey", new Color(0.26f, 0.28f, 0.31f), 0.5f, 0.6f);
        Material chairOrangeMat = GetOrCreateMaterial("Chair_Orange", new Color(0.94f, 0.36f, 0.14f), 0.55f, 0.05f);
        Material aluminumMat = GetOrCreateMaterial("Aluminum_Silver", new Color(0.76f, 0.79f, 0.82f), 0.65f, 0.7f);
        Material curtainLightMat = GetOrCreateMaterial("Curtain_LimeGreen", new Color(0.58f, 0.71f, 0.40f), 0.15f, 0f);
        Material curtainDarkMat = GetOrCreateMaterial("Curtain_DarkGreen", new Color(0.22f, 0.54f, 0.21f), 0.15f, 0f);
        Material chalkboardMat = GetOrCreateMaterial("Board_Dark", new Color(0.12f, 0.15f, 0.17f), 0.4f, 0.05f);
        Material whiteboardMat = GetOrCreateMaterial("Board_White", new Color(0.96f, 0.97f, 0.98f), 0.75f, 0.05f);
        Material boardFrameMat = GetOrCreateMaterial("Board_WoodFrame", new Color(0.42f, 0.29f, 0.18f), 0.4f, 0.05f);
        Material glassMat = GetOrCreateTransparentMaterial("Glass_Door", new Color(0.72f, 0.86f, 0.94f, 0.32f));

        Material lightOnMat = GetOrCreateEmissiveMaterial("Light_Tube_On", Color.white, new Color(1f, 0.98f, 0.92f) * 2.4f);
        Material lightOffMat = GetOrCreateMaterial("Light_Tube_Off", new Color(0.70f, 0.73f, 0.76f), 0.5f, 0f);
        Material ledOnMat = GetOrCreateEmissiveMaterial("LED_Green_On", new Color(0.15f, 0.95f, 0.35f), new Color(0.15f, 0.95f, 0.35f) * 2.5f);
        Material ledOffMat = GetOrCreateMaterial("LED_Off", new Color(0.2f, 0.22f, 0.24f), 0.3f, 0f);

        // Root Object (ชื่อ TC2_301_Room สำหรับรับ SendMessage จากหน้าเว็บ React)
        GameObject root = new GameObject("TC2_301_Room");
        Undo.RegisterCreatedObjectUndo(root, "Build Room TC2-301");
        RoomDeviceController deviceCtrl = root.AddComponent<RoomDeviceController>();
        deviceCtrl.lightOnMaterial = lightOnMat;
        deviceCtrl.lightOffMaterial = lightOffMat;
        deviceCtrl.ledOnMaterial = ledOnMat;
        deviceCtrl.ledOffMaterial = ledOffMat;

        float halfW = RoomWidth * 0.5f;
        float halfL = RoomLength * 0.5f;

        // ==================== 1. พื้นห้อง (Floor) ====================
        GameObject floorGroup = CreateGroup("Floor", root.transform, Vector3.zero);
        CreateBox("Floor_Slab", floorGroup.transform, new Vector3(0f, -0.05f, 0f), new Vector3(RoomWidth, 0.1f, RoomLength), floorMat);

        // เส้นตารางกระเบื้องบางๆ บนพื้นให้ดูมีมิติเหมือนกระเบื้องห้องจริง
        Material groutMat = GetOrCreateMaterial("Floor_Grout", new Color(0.83f, 0.79f, 0.72f), 0.3f, 0f);
        for (int x = -4; x <= 4; x++)
        {
            CreateBox($"TileLine_X_{x}", floorGroup.transform, new Vector3(x, 0.002f, 0f), new Vector3(0.015f, 0.002f, RoomLength), groutMat, false);
        }
        for (int z = -6; z <= 6; z++)
        {
            CreateBox($"TileLine_Z_{z}", floorGroup.transform, new Vector3(0f, 0.002f, z), new Vector3(RoomWidth, 0.002f, 0.015f), groutMat, false);
        }

        // ==================== 2. ฝ้าเพดาน + โคมไฟ (One-Way Ceiling) ====================
        // ไม่ใส่โปรเจกเตอร์ตามที่ระบุ
        GameObject ceilingGroup = CreateOneWayGroup("Ceiling", root.transform, new Vector3(0f, RoomHeight, 0f), Vector3.down);
        CreateBox("Ceiling_Slab", ceilingGroup.transform, new Vector3(0f, 0.05f, 0f), new Vector3(RoomWidth, 0.1f, RoomLength), ceilingTealMat);
        // รางท่อสายไฟสีขาวกลางเพดาน (เหมือนในรูปห้องจริง)
        CreateBox("Ceiling_Conduit_Main", ceilingGroup.transform, new Vector3(-0.35f, -0.06f, 0f), new Vector3(0.28f, 0.08f, RoomLength - 0.4f), whitePlasticMat);

        // โคมไฟนีออนเพดาน 3 แถว x 4 ช่วง = 12 ดวง
        float[] lightCols = { -3.1f, 0.25f, 3.2f };
        float[] lightRows = { -4.8f, -1.6f, 1.6f, 4.8f };
        for (int c = 0; c < lightCols.Length; c++)
        {
            for (int r = 0; r < lightRows.Length; r++)
            {
                GameObject fixture = CreateGroup($"LightFixture_{c}_{r}", ceilingGroup.transform, new Vector3(lightCols[c], -0.03f, lightRows[r]));
                CreateBox("Frame", fixture.transform, Vector3.zero, new Vector3(0.36f, 0.05f, 1.25f), whitePlasticMat, false);
                GameObject tube = CreateBox("Tube", fixture.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.26f, 0.025f, 1.15f), lightOnMat, false);
                deviceCtrl.lightTubeRenderers.Add(tube.GetComponent<MeshRenderer>());
            }
        }

        // แสงไฟจริงในห้อง (แยกออกจาก OneWayWall เพื่อให้ส่องสว่างตลอดแม้เพดานถูกซ่อน)
        GameObject lightsHolder = CreateGroup("Room_PointLights", root.transform, Vector3.zero);
        Vector3[] lightPositions =
        {
            new Vector3(-2.5f, 2.9f, -3.5f),
            new Vector3( 2.5f, 2.9f, -3.5f),
            new Vector3(-2.5f, 2.9f,  3.5f),
            new Vector3( 2.5f, 2.9f,  3.5f)
        };
        for (int i = 0; i < lightPositions.Length; i++)
        {
            GameObject lObj = new GameObject($"RoomLight_{i + 1}");
            lObj.transform.SetParent(lightsHolder.transform, false);
            lObj.transform.localPosition = lightPositions[i];
            Light pl = lObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.97f, 0.92f);
            pl.range = 11f;
            pl.intensity = 1.6f;
            pl.shadows = LightShadows.None;
            deviceCtrl.roomLights.Add(pl);
        }

        // ==================== 3. ผนังทิศเหนือ - หน้าห้อง (Z = +7) ====================
        GameObject northWall = CreateOneWayGroup("Wall_North_Front", root.transform, new Vector3(0f, RoomHeight * 0.5f, halfL), Vector3.back);
        CreateBox("Wall_Panel", northWall.transform, new Vector3(0f, 0f, WallThickness * 0.5f), new Vector3(RoomWidth, RoomHeight, WallThickness), wallYellowMat);
        CreateBox("Baseboard", northWall.transform, new Vector3(0f, -RoomHeight * 0.5f + 0.06f, -0.01f), new Vector3(RoomWidth, 0.12f, 0.03f), baseboardMat, false);

        // เสาปูนมุมห้อง
        CreateBox("Pillar_NW", northWall.transform, new Vector3(-halfW + 0.18f, 0f, -0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);
        CreateBox("Pillar_NE", northWall.transform, new Vector3( halfW - 0.18f, 0f, -0.06f), new Vector3(0.36f, RoomHeight, 0.16f), columnMat);

        // กระดานหน้าห้อง (กระดานดำตรงกลาง + บอร์ดขาวซ้ายขวา ตามรูปจริง)
        CreateBox("Board_Frame", northWall.transform, new Vector3(0f, 0.15f, -0.03f), new Vector3(6.8f, 1.45f, 0.05f), boardFrameMat);
        CreateBox("Board_Center_Dark", northWall.transform, new Vector3(0f, 0.15f, -0.06f), new Vector3(3.4f, 1.32f, 0.02f), chalkboardMat);
        CreateBox("Board_Left_White", northWall.transform, new Vector3(-2.5f, 0.15f, -0.06f), new Vector3(1.55f, 1.32f, 0.02f), whiteboardMat);
        CreateBox("Board_Right_White", northWall.transform, new Vector3( 2.5f, 0.15f, -0.06f), new Vector3(1.55f, 1.32f, 0.02f), whiteboardMat);
        CreateBox("Board_Tray", northWall.transform, new Vector3(0f, -0.56f, -0.09f), new Vector3(6.8f, 0.04f, 0.10f), aluminumMat);

        // ลำโพงติดผนังมุมบนซ้าย-ขวา
        CreateBox("Speaker_L", northWall.transform, new Vector3(-4.3f, 1.2f, -0.12f), new Vector3(0.24f, 0.36f, 0.20f), darkGrillMat, false);
        CreateBox("Speaker_R", northWall.transform, new Vector3( 4.3f, 1.2f, -0.12f), new Vector3(0.24f, 0.36f, 0.20f), darkGrillMat, false);

        // ==================== 4. ผนังทิศใต้ - หลังห้อง/ประตูทางเข้า (Z = -7) ====================
        GameObject southWall = CreateOneWayGroup("Wall_South_Entrance", root.transform, new Vector3(0f, RoomHeight * 0.5f, -halfL), Vector3.forward);
        // แบ่งผนังเว้นช่องประตูกระจกฝั่งซ้าย (X = -3.6 ถึง -1.6)
        CreateBox("Wall_RightSection", southWall.transform, new Vector3(1.7f, 0f, -WallThickness * 0.5f), new Vector3(6.6f, RoomHeight, WallThickness), wallYellowMat);
        CreateBox("Wall_LeftCorner", southWall.transform, new Vector3(-4.3f, 0f, -WallThickness * 0.5f), new Vector3(1.4f, RoomHeight, WallThickness), wallYellowMat);
        CreateBox("Wall_AboveDoor", southWall.transform, new Vector3(-2.6f, 1.2f, -WallThickness * 0.5f), new Vector3(2.0f, 1.1f, WallThickness), wallYellowMat);

        // ประตูกระจกบานคู่กรอบอะลูมิเนียม
        BuildDoubleGlassDoor(southWall.transform, new Vector3(-2.6f, -0.55f, 0f), aluminumMat, glassMat);

        // ==================== 5. ผนังทิศตะวันตก - ฝั่งหน้าต่างม่านสีเขียว + แอร์ 2 ตัว (X = -5) ====================
        GameObject westWall = CreateOneWayGroup("Wall_West_Windows", root.transform, new Vector3(-halfW, RoomHeight * 0.5f, 0f), Vector3.right);
        CreateBox("Wall_Panel", westWall.transform, new Vector3(-WallThickness * 0.5f, 0f, 0f), new Vector3(WallThickness, RoomHeight, RoomLength), wallYellowMat);
        CreateBox("Baseboard", westWall.transform, new Vector3(0.01f, -RoomHeight * 0.5f + 0.06f, 0f), new Vector3(0.03f, 0.12f, RoomLength), baseboardMat, false);

        // เสาปูนแบ่งช่วงผนัง
        float[] pillarZ = { -3.5f, 0f, 3.5f };
        for (int i = 0; i < pillarZ.Length; i++)
        {
            CreateBox($"Pillar_W_{i}", westWall.transform, new Vector3(0.06f, 0f, pillarZ[i]), new Vector3(0.16f, RoomHeight, 0.34f), columnMat);
        }

        // ผ้าม่านสีเขียว 4 ช่วง (ตามรูปจริง: เขียวอ่อนคาดแถบเขียวเข้มด้านล่าง)
        float[] curtainZ = { -5.1f, -1.75f, 1.75f, 5.1f };
        for (int i = 0; i < curtainZ.Length; i++)
        {
            BuildCurtainSet(westWall.transform, $"Curtain_W_{i + 1}", new Vector3(0.07f, -0.15f, curtainZ[i]), Quaternion.identity, 2.4f, 1.55f, curtainLightMat, curtainDarkMat, aluminumMat);
        }

        // แอร์ติดผนังด้านบนตัวที่ 1 และ 2 (ฝั่งผนังม่านเขียว)
        BuildWallAC(westWall.transform, "AC_1", new Vector3(0.16f, 1.38f, -2.2f), Quaternion.identity, whitePlasticMat, darkGrillMat, ledOnMat, deviceCtrl);
        BuildWallAC(westWall.transform, "AC_2", new Vector3(0.16f, 1.38f,  2.2f), Quaternion.identity, whitePlasticMat, darkGrillMat, ledOnMat, deviceCtrl);

        // พัดลมเติมอากาศติดผนังตัวที่ 1 (อยู่ใต้แอร์เหมือนในรูปห้องจริง)
        BuildVentilationUnit(westWall.transform, "Vent_1", new Vector3(0.08f, 0.93f, -2.2f), Quaternion.Euler(0f, 90f, 0f), whitePlasticMat, darkGrillMat, ledOffMat, deviceCtrl);

        // ==================== 6. ผนังทิศตะวันออก - ฝั่งตรงข้าม + แอร์ 2 ตัว (X = +5) ====================
        GameObject eastWall = CreateOneWayGroup("Wall_East_Opposite", root.transform, new Vector3(halfW, RoomHeight * 0.5f, 0f), Vector3.left);
        CreateBox("Wall_Panel", eastWall.transform, new Vector3(WallThickness * 0.5f, 0f, 0f), new Vector3(WallThickness, RoomHeight, RoomLength), wallYellowMat);
        CreateBox("Baseboard", eastWall.transform, new Vector3(-0.01f, -RoomHeight * 0.5f + 0.06f, 0f), new Vector3(0.03f, 0.12f, RoomLength), baseboardMat, false);

        for (int i = 0; i < pillarZ.Length; i++)
        {
            CreateBox($"Pillar_E_{i}", eastWall.transform, new Vector3(-0.06f, 0f, pillarZ[i]), new Vector3(0.16f, RoomHeight, 0.34f), columnMat);
        }

        // ช่องกระจกช่องแสงด้านบนฝั่งทางเดิน
        float[] glassBaysZ = { -5.1f, -1.75f, 1.75f, 5.1f };
        for (int i = 0; i < glassBaysZ.Length; i++)
        {
            BuildHallwayWindow(eastWall.transform, $"HallWindow_{i + 1}", new Vector3(-0.02f, 0.10f, glassBaysZ[i]), 2.3f, 1.1f, aluminumMat, glassMat);
        }

        // แอร์ติดผนังด้านบนตัวที่ 3 และ 4 (รวมทั้งหมด 4 ตัวตามที่ระบุ)
        BuildWallAC(eastWall.transform, "AC_3", new Vector3(-0.16f, 1.38f, -2.2f), Quaternion.Euler(0f, 180f, 0f), whitePlasticMat, darkGrillMat, ledOnMat, deviceCtrl);
        BuildWallAC(eastWall.transform, "AC_4", new Vector3(-0.16f, 1.38f,  2.2f), Quaternion.Euler(0f, 180f, 0f), whitePlasticMat, darkGrillMat, ledOnMat, deviceCtrl);

        // พัดลมเติมอากาศติดผนังตัวที่ 2
        BuildVentilationUnit(eastWall.transform, "Vent_2", new Vector3(-0.08f, 0.93f, 2.2f), Quaternion.Euler(0f, -90f, 0f), whitePlasticMat, darkGrillMat, ledOffMat, deviceCtrl);

        // ==================== 7. โต๊ะเรียนหน้าไม้ + เก้าอี้สีส้ม (โล่งสะอาด ไม่มีของจุกจิก) ====================
        GameObject furnitureGroup = CreateGroup("Furniture_Clean", root.transform, Vector3.zero);

        // จัดชุดโต๊ะเกาะคู่ 2 ฝั่ง x 3 แถว = 6 ชุด (ชุดละ 2 โต๊ะชนกัน + เก้าอี้สีส้ม 4 ตัว)
        float[] islandX = { -2.1f, 2.1f };
        float[] islandZ = { -2.8f, 0.4f, 3.6f };

        int clusterIdx = 1;
        for (int ix = 0; ix < islandX.Length; ix++)
        {
            for (int iz = 0; iz < islandZ.Length; iz++)
            {
                BuildTableCluster(
                    furnitureGroup.transform,
                    $"TableCluster_{clusterIdx++}",
                    new Vector3(islandX[ix], 0f, islandZ[iz]),
                    woodTableMat,
                    tableLegMat,
                    chairOrangeMat,
                    aluminumMat
                );
            }
        }

        // โต๊ะเจ้าหน้าที่/อาจารย์ด้านหลังห้อง (โล่งสะอาด ไม่วางของจุกจิก)
        GameObject staffDesk = CreateGroup("Staff_Desk", furnitureGroup.transform, new Vector3(2.2f, 0f, -5.4f));
        BuildSingleTable(staffDesk.transform, "Desk_Main", Vector3.zero, 1.8f, 0.8f, woodTableMat, tableLegMat);
        BuildOrangeChair(staffDesk.transform, "Staff_Chair", new Vector3(0f, 0f, -0.65f), Quaternion.identity, darkGrillMat, aluminumMat);

        // อัปเดต Cache ของ OneWayWall ทุกชิ้นหลังสร้างลูกเสร็จ
        OneWayWall[] walls = root.GetComponentsInChildren<OneWayWall>(true);
        for (int i = 0; i < walls.Length; i++)
        {
            walls[i].CacheRenderers();
        }

        // ==================== 8. ตั้งค่ากล้องและแสงหลัก ====================
        SetupCameraAndLighting();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log("✅ สร้างโมเดลห้อง TC2-301 (One-Way Visibility + แอร์ 4 ตัว) เสร็จสมบูรณ์!");
    }

    private static void BuildWallAC(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        Material bodyMat,
        Material grillMat,
        Material ledMat,
        RoomDeviceController ctrl)
    {
        GameObject ac = CreateGroup(name, parent, localPos);
        ac.transform.localRotation = localRot;

        // ตัวเครื่องแอร์แขวนผนังทรงยาว
        CreateBox("AC_Body", ac.transform, Vector3.zero, new Vector3(0.32f, 0.34f, 1.45f), bodyMat);
        CreateBox("AC_FrontBevel", ac.transform, new Vector3(0.14f, 0.03f, 0f), new Vector3(0.06f, 0.24f, 1.41f), bodyMat, false);
        CreateBox("AC_VentSlot", ac.transform, new Vector3(0.13f, -0.12f, 0f), new Vector3(0.07f, 0.06f, 1.34f), grillMat, false);

        // บานสวิงแอร์ (ขยับเปิด-ปิดตามคำสั่งจากหน้าเว็บ)
        GameObject louverPivot = CreateGroup("Louver_Pivot", ac.transform, new Vector3(0.16f, -0.13f, 0f));
        CreateBox("Louver_Flap", louverPivot.transform, new Vector3(0.02f, -0.01f, 0f), new Vector3(0.05f, 0.015f, 1.32f), bodyMat, false);
        ctrl.acLouvers.Add(louverPivot.transform);

        // ไฟสถานะ LED สีเขียวบนหน้าแอร์
        GameObject led = CreateBox("Status_LED", ac.transform, new Vector3(0.175f, 0.02f, 0.55f), new Vector3(0.015f, 0.025f, 0.06f), ledMat, false);
        ctrl.acLedRenderers.Add(led.GetComponent<MeshRenderer>());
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
        CreateBox("Vent_Aperture", vent.transform, new Vector3(0f, 0f, 0.06f), new Vector3(0.22f, 0.22f, 0.03f), bladeMat, false);

        // ใบพัดหมุนได้เมื่อสั่งเปิดพัดลมเติมอากาศ
        GameObject rotor = CreateGroup("Fan_Rotor", vent.transform, new Vector3(0f, 0f, 0.08f));
        CreateBox("Blade_1", rotor.transform, Vector3.zero, new Vector3(0.19f, 0.038f, 0.015f), bodyMat, false);
        GameObject b2 = CreateBox("Blade_2", rotor.transform, Vector3.zero, new Vector3(0.038f, 0.19f, 0.015f), bodyMat, false);
        b2.transform.localRotation = Quaternion.identity;
        ctrl.ventFanRotors.Add(rotor.transform);

        GameObject led = CreateBox("Status_LED", vent.transform, new Vector3(0.18f, 0.13f, 0.075f), new Vector3(0.03f, 0.02f, 0.015f), ledMat, false);
        ctrl.ventLedRenderers.Add(led.GetComponent<MeshRenderer>());
    }

    private static void BuildCurtainSet(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        float width,
        float height,
        Material lightGreenMat,
        Material darkGreenMat,
        Material rodMat)
    {
        GameObject group = CreateGroup(name, parent, localPos);
        group.transform.localRotation = localRot;

        // ราวผ้าม่าน
        CreateBox("Curtain_Rod", group.transform, new Vector3(0.02f, height * 0.5f + 0.05f, 0f), new Vector3(0.04f, 0.035f, width + 0.2f), rodMat, false);

        // จีบผ้าม่านเรียงกันให้ดูมีมิติ
        int pleats = 8;
        float pleatWidth = width / pleats;
        for (int i = 0; i < pleats; i++)
        {
            float zOffset = -width * 0.5f + pleatWidth * (i + 0.5f);
            float depthWave = (i % 2 == 0) ? 0.015f : -0.015f;

            CreateBox($"Pleat_Body_{i}", group.transform, new Vector3(depthWave, 0.05f, zOffset), new Vector3(0.05f, height - 0.1f, pleatWidth * 0.94f), lightGreenMat);
            // แถบคาดสีเขียวเข้มด้านล่าง 2 เส้นตามผ้าม่านจริงในรูป
            CreateBox($"Pleat_Stripe1_{i}", group.transform, new Vector3(depthWave + 0.005f, -height * 0.5f + 0.34f, zOffset), new Vector3(0.055f, 0.14f, pleatWidth * 0.94f), darkGreenMat, false);
            CreateBox($"Pleat_Stripe2_{i}", group.transform, new Vector3(depthWave + 0.005f, -height * 0.5f + 0.12f, zOffset), new Vector3(0.055f, 0.09f, pleatWidth * 0.94f), darkGreenMat, false);
        }
    }

    private static void BuildDoubleGlassDoor(Transform parent, Vector3 localPos, Material frameMat, Material glassMat)
    {
        GameObject door = CreateGroup("Entrance_GlassDoor", parent, localPos);
        float doorW = 2.0f;
        float doorH = 2.4f;

        CreateBox("Frame_Top", door.transform, new Vector3(0f, doorH * 0.5f - 0.04f, 0f), new Vector3(doorW, 0.08f, 0.14f), frameMat);
        CreateBox("Frame_Left", door.transform, new Vector3(-doorW * 0.5f + 0.04f, 0f, 0f), new Vector3(0.08f, doorH, 0.14f), frameMat);
        CreateBox("Frame_Right", door.transform, new Vector3(doorW * 0.5f - 0.04f, 0f, 0f), new Vector3(0.08f, doorH, 0.14f), frameMat);
        CreateBox("Frame_CenterMullion", door.transform, Vector3.zero, new Vector3(0.07f, doorH, 0.08f), frameMat);
        CreateBox("Frame_MidRail", door.transform, new Vector3(0f, -0.15f, 0f), new Vector3(doorW - 0.1f, 0.07f, 0.07f), frameMat, false);

        CreateBox("Glass_Left", door.transform, new Vector3(-0.48f, 0f, 0f), new Vector3(0.88f, doorH - 0.14f, 0.02f), glassMat, false);
        CreateBox("Glass_Right", door.transform, new Vector3(0.48f, 0f, 0f), new Vector3(0.88f, doorH - 0.14f, 0.02f), glassMat, false);

        CreateBox("Handle_L", door.transform, new Vector3(-0.10f, -0.05f, 0.06f), new Vector3(0.025f, 0.28f, 0.04f), frameMat, false);
        CreateBox("Handle_R", door.transform, new Vector3( 0.10f, -0.05f, 0.06f), new Vector3(0.025f, 0.28f, 0.04f), frameMat, false);
    }

    private static void BuildHallwayWindow(Transform parent, string name, Vector3 localPos, float width, float height, Material frameMat, Material glassMat)
    {
        GameObject win = CreateGroup(name, parent, localPos);
        CreateBox("Frame_Top", win.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.08f, 0.06f, width), frameMat, false);
        CreateBox("Frame_Bottom", win.transform, new Vector3(0f, -height * 0.5f, 0f), new Vector3(0.08f, 0.06f, width), frameMat, false);
        CreateBox("Frame_L", win.transform, new Vector3(0f, 0f, -width * 0.5f), new Vector3(0.08f, height, 0.06f), frameMat, false);
        CreateBox("Frame_R", win.transform, new Vector3(0f, 0f,  width * 0.5f), new Vector3(0.08f, height, 0.06f), frameMat, false);
        CreateBox("Frame_Mid", win.transform, Vector3.zero, new Vector3(0.07f, height, 0.05f), frameMat, false);
        CreateBox("Glass", win.transform, Vector3.zero, new Vector3(0.02f, height - 0.08f, width - 0.08f), glassMat, false);
    }

    private static void BuildTableCluster(
        Transform parent,
        string name,
        Vector3 pos,
        Material woodMat,
        Material legMat,
        Material chairMat,
        Material metalMat)
    {
        GameObject cluster = CreateGroup(name, parent, pos);

        // โต๊ะไม้ 2 ตัวหันชนกันเป็นเกาะกลาง
        BuildSingleTable(cluster.transform, "Table_Front", new Vector3(0f, 0f,  0.38f), 2.1f, 0.72f, woodMat, legMat);
        BuildSingleTable(cluster.transform, "Table_Back",  new Vector3(0f, 0f, -0.38f), 2.1f, 0.72f, woodMat, legMat);

        // เก้าอี้สีส้ม 4 ตัว รอบโต๊ะ
        BuildOrangeChair(cluster.transform, "Chair_1", new Vector3(-0.55f, 0f,  0.95f), Quaternion.Euler(0f, 180f, 0f), chairMat, metalMat);
        BuildOrangeChair(cluster.transform, "Chair_2", new Vector3( 0.55f, 0f,  0.95f), Quaternion.Euler(0f, 180f, 0f), chairMat, metalMat);
        BuildOrangeChair(cluster.transform, "Chair_3", new Vector3(-0.55f, 0f, -0.95f), Quaternion.identity, chairMat, metalMat);
        BuildOrangeChair(cluster.transform, "Chair_4", new Vector3( 0.55f, 0f, -0.95f), Quaternion.identity, chairMat, metalMat);
    }

    private static void BuildSingleTable(Transform parent, string name, Vector3 pos, float width, float depth, Material topMat, Material legMat)
    {
        GameObject table = CreateGroup(name, parent, pos);
        float height = 0.75f;

        // หน้าโต๊ะไม้
        CreateBox("TableTop", table.transform, new Vector3(0f, height - 0.02f, 0f), new Vector3(width, 0.04f, depth), topMat);
        // แผงบังขาใต้โต๊ะ
        CreateBox("ModestyPanel", table.transform, new Vector3(0f, height - 0.22f, 0f), new Vector3(width - 0.14f, 0.34f, 0.025f), topMat);

        // ขาโต๊ะเหล็กสีเทาเข้มซ้าย-ขวา
        float legX = width * 0.5f - 0.07f;
        CreateBox("Leg_L", table.transform, new Vector3(-legX, (height - 0.04f) * 0.5f, 0f), new Vector3(0.05f, height - 0.04f, depth * 0.75f), legMat);
        CreateBox("Leg_R", table.transform, new Vector3( legX, (height - 0.04f) * 0.5f, 0f), new Vector3(0.05f, height - 0.04f, depth * 0.75f), legMat);
    }

    private static void BuildOrangeChair(Transform parent, string name, Vector3 pos, Quaternion rot, Material seatMat, Material legMat)
    {
        GameObject chair = CreateGroup(name, parent, pos);
        chair.transform.localRotation = rot;

        float seatY = 0.44f;
        CreateBox("Seat", chair.transform, new Vector3(0f, seatY, 0f), new Vector3(0.44f, 0.04f, 0.44f), seatMat);
        CreateBox("Backrest", chair.transform, new Vector3(0f, seatY + 0.22f, -0.20f), new Vector3(0.42f, 0.38f, 0.035f), seatMat);

        // ขาเก้าอี้ 4 ขา
        float lx = 0.18f;
        float lz = 0.18f;
        CreateBox("Leg_FL", chair.transform, new Vector3(-lx, seatY * 0.5f,  lz), new Vector3(0.028f, seatY, 0.028f), legMat, false);
        CreateBox("Leg_FR", chair.transform, new Vector3( lx, seatY * 0.5f,  lz), new Vector3(0.028f, seatY, 0.028f), legMat, false);
        CreateBox("Leg_BL", chair.transform, new Vector3(-lx, seatY * 0.5f, -lz), new Vector3(0.028f, seatY, 0.028f), legMat, false);
        CreateBox("Leg_BR", chair.transform, new Vector3( lx, seatY * 0.5f, -lz), new Vector3(0.028f, seatY, 0.028f), legMat, false);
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
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f); // สีดำเข้มกลืนกับขอบ Vignette บนหน้าเว็บ
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 100f;

        RoomCameraController camCtrl = cam.GetComponent<RoomCameraController>();
        if (camCtrl == null)
        {
            camCtrl = cam.gameObject.AddComponent<RoomCameraController>();
        }
        camCtrl.target = new Vector3(0f, 1.0f, 0f);
        camCtrl.distance = 16.5f;
        camCtrl.yaw = -38f;
        camCtrl.pitch = 32f;
        camCtrl.ApplyTransformImmediate();

        // แสงอาทิตย์หลัก + Ambient สว่างนุ่มนวลทั่วห้อง
        Light dirLight = Object.FindFirstObjectByType<Light>();
        if (dirLight != null && dirLight.type == LightType.Directional)
        {
            dirLight.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            dirLight.color = new Color(1f, 0.98f, 0.94f);
            dirLight.intensity = 1.1f;
            dirLight.shadows = LightShadows.Soft;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.75f, 0.78f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.65f, 0.64f, 0.60f);
        RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.38f);
    }

    private static GameObject CreateGroup(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go;
    }

    private static GameObject CreateOneWayGroup(string name, Transform parent, Vector3 localPos, Vector3 inwardNormal)
    {
        GameObject go = CreateGroup(name, parent, localPos);
        OneWayWall oww = go.AddComponent<OneWayWall>();
        oww.inwardNormal = inwardNormal;
        return go;
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = false)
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

        if (!withCollider)
        {
            Collider col = box.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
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
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateEmissiveMaterial(string name, Color baseColor, Color emissionColor)
    {
        Material mat = GetOrCreateMaterial(name, baseColor, 0.8f, 0f);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.SetColor("_EmissionColor", emissionColor);
        }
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
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent in URP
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
