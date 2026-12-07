using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Runtime loader, normal smoother, and Nordic PBR + emission enhancer for Colab/Hunyuan3D-2
/// generated <c>.glb</c> assets stored under <c>res://Assets/Models/Generated/</c>.
/// </summary>
public static class GeneratedAssetLibrary
{
    public const string SeitaRunestone = "01_seita_runestone_game";
    public const string ProvisionBarrel = "02_iron_hooped_barrel_game";
    public const string ClassStrongbox = "03_class_strongbox_game";
    public const string BogIronWarhammer = "04_bog_iron_warhammer_game";
    public const string RovakylaVillageWell = "05_rovakyla_village_well_game";
    public const string LaplandCandleSpruce = "06_lapland_candle_spruce_game";
    public const string HirsiLogCabin = "07_hirsi_log_cabin_game";
    public const string FrozenVikingDrakkar = "08_frozen_viking_drakkar_game";
    public const string SoturiWarriorApose = "09_soturi_warrior_apose_game";
    public const string VornaIronAntleredWarden = "10_vorna_iron_antlered_warden_game";

    // Run 2 (Sauna v2) assets
    public const string BarrelOakV2 = "01_barrel_oak_v2_game";
    public const string SmithyHornedAnvil = "02_smithy_horned_anvil_game";
    public const string RunicTreasureCache = "03_runic_treasure_cache_game";
    public const string VikingShieldAndAxe = "04_viking_shield_and_axe_game";
    public const string KultajokiGoldSluice = "05_kultajoki_gold_sluice_game";
    public const string CursedAntlerCairn = "06_cursed_antler_cairn_game";
    public const string GraniteWaystoneArch = "07_granite_waystone_arch_game";
    public const string JoulupukkiCarvedSleigh = "08_joulupukki_carved_sleigh_game";
    public const string DraugrFrostChampion = "09_draugr_frost_champion_game";
    public const string VornaWardenV2Sharp = "10_vorna_warden_v2_sharp_game";

    // Run 3 (D&D Monsters Wave 1) assets
    public const string IceMephit = "r03_01_ice_mephit_game";
    public const string WinterWolf = "r03_02_winter_wolf_game";
    public const string Owlbear = "r03_03_owlbear_game";
    public const string Banshee = "r03_04_banshee_game";
    public const string FrostTroll = "r03_05_frost_troll_game";
    public const string FrostGiant = "r03_06_frost_giant_game";
    public const string AbominableYeti = "r03_07_abominable_yeti_game";
    public const string BarrowWight = "r03_08_barrow_wight_game";
    public const string Remorhaz = "r03_09_remorhaz_game";
    public const string YoungWhiteDragon = "r03_10_young_white_dragon_game";

    // Run 4 (D&D Monsters Wave 2 — Undead, Blights & Fey) assets
    public const string WillOWisp = "r04_01_will_o_wisp_game";
    public const string TwigBlight = "r04_02_twig_blight_game";
    public const string NeedleBlight = "r04_03_needle_blight_game";
    public const string VineBlight = "r04_04_vine_blight_game";
    public const string SkeletonWarrior = "r04_05_skeleton_warrior_game";
    public const string GhoulStalker = "r04_06_ghoul_stalker_game";
    public const string WraithReaper = "r04_07_wraith_reaper_game";
    public const string RevenantKnight = "r04_08_revenant_knight_game";
    public const string GreenHag = "r04_09_green_hag_game";
    public const string IceDevil = "r04_10_ice_devil_game";

    // Run 5 (D&D Monsters Wave 3 — Beasts, Werebeasts & Wilderness Titans) assets
    public const string DireTimberWolf = "r05_01_dire_timber_wolf_game";
    public const string KontioGrizzlyBear = "r05_02_kontio_grizzly_bear_game";
    public const string AhmaWolverine = "r05_03_ahma_wolverine_game";
    public const string SaberToothedTiger = "r05_04_saber_toothed_tiger_game";
    public const string GiantElk = "r05_05_giant_elk_game";
    public const string WerewolfBerserker = "r05_06_werewolf_berserker_game";
    public const string WerebearGuardian = "r05_07_werebear_guardian_game";
    public const string Manticore = "r05_08_manticore_game";
    public const string ArcticMammoth = "r05_09_arctic_mammoth_game";
    public const string FrostTreant = "r05_10_frost_treant_game";

    public static readonly string[] AllAssetIds =
    {
        SeitaRunestone,
        ProvisionBarrel,
        ClassStrongbox,
        BogIronWarhammer,
        RovakylaVillageWell,
        LaplandCandleSpruce,
        HirsiLogCabin,
        FrozenVikingDrakkar,
        SoturiWarriorApose,
        VornaIronAntleredWarden,
        BarrelOakV2,
        SmithyHornedAnvil,
        RunicTreasureCache,
        VikingShieldAndAxe,
        KultajokiGoldSluice,
        CursedAntlerCairn,
        GraniteWaystoneArch,
        JoulupukkiCarvedSleigh,
        DraugrFrostChampion,
        VornaWardenV2Sharp,
        IceMephit,
        WinterWolf,
        Owlbear,
        Banshee,
        FrostTroll,
        FrostGiant,
        AbominableYeti,
        BarrowWight,
        Remorhaz,
        YoungWhiteDragon,
        WillOWisp,
        TwigBlight,
        NeedleBlight,
        VineBlight,
        SkeletonWarrior,
        GhoulStalker,
        WraithReaper,
        RevenantKnight,
        GreenHag,
        IceDevil,
        DireTimberWolf,
        KontioGrizzlyBear,
        AhmaWolverine,
        SaberToothedTiger,
        GiantElk,
        WerewolfBerserker,
        WerebearGuardian,
        Manticore,
        ArcticMammoth,
        FrostTreant
    };

    private const string GeneratedBaseResPath = "res://Assets/Models/Generated/";

    private sealed record CachedSurfacePart(ArrayMesh Mesh, StandardMaterial3D Material, Transform3D LocalTransform);

    private static readonly Dictionary<string, List<CachedSurfacePart>?> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Instantiates a cached <see cref="Node3D"/> hierarchy containing smoothed <see cref="MeshInstance3D"/> surfaces
    /// and tuned PBR + emission materials for <paramref name="assetId"/>, or returns <c>null</c> if unavailable.
    /// </summary>
    public static Node3D? InstantiateAsset(string assetId, Vector3 scale, string? nodeName = null)
    {
        List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
        if (parts is null || parts.Count == 0)
        {
            return null;
        }

        Node3D container = new()
        {
            Name = nodeName ?? assetId,
            Scale = scale
        };

        for (int i = 0; i < parts.Count; i++)
        {
            CachedSurfacePart part = parts[i];
            MeshInstance3D mi = new()
            {
                Name = $"Part_{i}",
                Mesh = part.Mesh,
                MaterialOverride = part.Material,
                Transform = part.LocalTransform
            };
            container.AddChild(mi);
        }

        return container;
    }

    /// <summary>
    /// Verifies that all registered <c>.glb</c> files load cleanly via <see cref="GltfDocument"/>,
    /// contain valid triangle geometry, and carry embedded albedo textures (even in headless mode).
    /// </summary>
    public static bool VerifyAllAssetsLoadable(out string diagnosticSummary)
    {
        int totalTris = 0;
        int loadedCount = 0;
        foreach (string assetId in AllAssetIds)
        {
            List<CachedSurfacePart>? parts = GetOrLoadCachedTemplate(assetId);
            if (parts is null || parts.Count == 0)
            {
                diagnosticSummary = $"Failed to load generated asset '{assetId}'.";
                return false;
            }

            int assetTris = 0;
            bool hasAlbedo = false;
            foreach (CachedSurfacePart part in parts)
            {
                assetTris += part.Mesh.GetFaces().Length / 3;
                if (part.Material.AlbedoTexture is not null)
                {
                    hasAlbedo = true;
                }
            }

            if (assetTris <= 0 || !hasAlbedo)
            {
                diagnosticSummary = $"Asset '{assetId}' invalid: tris={assetTris}, hasAlbedo={hasAlbedo}.";
                return false;
            }

            totalTris += assetTris;
            loadedCount++;
        }

        diagnosticSummary = $"{loadedCount}/{AllAssetIds.Length} GLBs verified ({totalTris:N0} total smoothed tris)";
        return true;
    }

    private static List<CachedSurfacePart>? GetOrLoadCachedTemplate(string assetId)
    {
        if (_cache.TryGetValue(assetId, out List<CachedSurfacePart>? cached))
        {
            return cached;
        }

        string resPath = $"{GeneratedBaseResPath}{assetId}.glb";
        if (!FileAccess.FileExists(resPath))
        {
            _cache[assetId] = null;
            return null;
        }

        byte[] bytes = FileAccess.GetFileAsBytes(resPath);
        if (bytes.Length == 0)
        {
            _cache[assetId] = null;
            return null;
        }

        using var doc = new GltfDocument();
        using var state = new GltfState();
        Error err = doc.AppendFromBuffer(bytes, string.Empty, state);
        if (err != Error.Ok)
        {
            GD.PushWarning($"[GeneratedAssetLibrary] AppendFromBuffer failed for {resPath}: {err}");
            _cache[assetId] = null;
            return null;
        }

        Node? root = doc.GenerateScene(state);
        if (root is null)
        {
            _cache[assetId] = null;
            return null;
        }

        var parts = new List<CachedSurfacePart>();
        try
        {
            CollectMeshParts(root, root, assetId, parts);
        }
        finally
        {
            root.Free();
        }

        _cache[assetId] = parts.Count > 0 ? parts : null;
        return _cache[assetId];
    }

    private static void CollectMeshParts(Node root, Node current, string assetId, List<CachedSurfacePart> parts)
    {
        if (current is MeshInstance3D mi && mi.Mesh is not null && mi.Mesh.GetSurfaceCount() > 0)
        {
            Transform3D relativeXform = ComputeTransformRelativeTo(root, mi);
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                ArrayMesh? smoothed = BuildSmoothMesh(mi.Mesh, s, creaseDegrees: 48f);
                if (smoothed is null)
                {
                    continue;
                }

                Material? rawMat = mi.GetActiveMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                Texture2D? albedoTex = rawMat is BaseMaterial3D baseMat ? baseMat.AlbedoTexture : null;
                StandardMaterial3D tunedMat = BuildEnhancedMaterial(assetId, albedoTex);
                parts.Add(new CachedSurfacePart(smoothed, tunedMat, relativeXform));
            }
        }

        foreach (Node child in current.GetChildren())
        {
            CollectMeshParts(root, child, assetId, parts);
        }
    }

    private static Transform3D ComputeTransformRelativeTo(Node root, Node3D target)
    {
        Transform3D xform = Transform3D.Identity;
        Node? cursor = target;
        while (cursor is not null && cursor != root)
        {
            if (cursor is Node3D n3)
            {
                xform = n3.Transform * xform;
            }
            cursor = cursor.GetParent();
        }
        return xform;
    }

    private static ArrayMesh? BuildSmoothMesh(Mesh srcMesh, int surfaceIndex, float creaseDegrees)
    {
        Godot.Collections.Array arrays = srcMesh.SurfaceGetArrays(surfaceIndex);
        if (arrays.Count <= (int)Mesh.ArrayType.Vertex)
        {
            return null;
        }

        Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (verts.Length < 3)
        {
            return null;
        }

        Vector2[] uvs = arrays.Count > (int)Mesh.ArrayType.TexUV
            ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()
            : Array.Empty<Vector2>();
        bool hasUvs = uvs.Length == verts.Length;

        int[] indices = arrays.Count > (int)Mesh.ArrayType.Index
            ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array()
            : Array.Empty<int>();

        int triCount = indices.Length >= 3 ? indices.Length / 3 : verts.Length / 3;
        if (triCount <= 0)
        {
            return null;
        }

        Vector3[] weightedFaceNormals = new Vector3[triCount];
        Vector3[] unitFaceNormals = new Vector3[triCount];
        var posBuckets = new Dictionary<(int X, int Y, int Z), List<int>>(verts.Length);

        for (int t = 0; t < triCount; t++)
        {
            int i0 = indices.Length >= 3 ? indices[t * 3] : t * 3;
            int i1 = indices.Length >= 3 ? indices[t * 3 + 1] : t * 3 + 1;
            int i2 = indices.Length >= 3 ? indices[t * 3 + 2] : t * 3 + 2;

            Vector3 p0 = verts[i0];
            Vector3 p1 = verts[i1];
            Vector3 p2 = verts[i2];

            // Compute area-weighted triangle normal using standard counter-clockwise winding.
            Vector3 cross = (p2 - p0).Cross(p1 - p0);
            float lenSq = cross.LengthSquared();
            weightedFaceNormals[t] = cross;
            unitFaceNormals[t] = lenSq > 1e-12f ? cross / MathF.Sqrt(lenSq) : Vector3.Up;

            AddFaceToPosBucket(posBuckets, p0, t);
            AddFaceToPosBucket(posBuckets, p1, t);
            AddFaceToPosBucket(posBuckets, p2, t);
        }

        float cosThreshold = MathF.Cos(Mathf.DegToRad(creaseDegrees));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int t = 0; t < triCount; t++)
        {
            Vector3 refNormal = unitFaceNormals[t];
            for (int c = 0; c < 3; c++)
            {
                int idx = indices.Length >= 3 ? indices[t * 3 + c] : t * 3 + c;
                Vector3 pos = verts[idx];
                Vector3 smooth = weightedFaceNormals[t];

                if (posBuckets.TryGetValue(QuantizePos(pos), out List<int>? incidentFaces))
                {
                    Vector3 accum = Vector3.Zero;
                    for (int k = 0; k < incidentFaces.Count; k++)
                    {
                        int otherFace = incidentFaces[k];
                        if (unitFaceNormals[otherFace].Dot(refNormal) >= cosThreshold)
                        {
                            accum += weightedFaceNormals[otherFace];
                        }
                    }

                    if (accum.LengthSquared() > 1e-12f)
                    {
                        smooth = accum;
                    }
                }

                Vector3 finalNormal = smooth.LengthSquared() > 1e-12f ? smooth.Normalized() : Vector3.Up;
                st.SetNormal(finalNormal);
                if (hasUvs)
                {
                    st.SetUV(uvs[idx]);
                }
                st.AddVertex(pos);
            }
        }

        if (hasUvs)
        {
            st.GenerateTangents();
        }

        return st.Commit();
    }

    private static (int X, int Y, int Z) QuantizePos(Vector3 p) =>
        ((int)MathF.Round(p.X * 2000f), (int)MathF.Round(p.Y * 2000f), (int)MathF.Round(p.Z * 2000f));

    private static void AddFaceToPosBucket(Dictionary<(int X, int Y, int Z), List<int>> buckets, Vector3 pos, int faceIdx)
    {
        (int X, int Y, int Z) key = QuantizePos(pos);
        if (!buckets.TryGetValue(key, out List<int>? list))
        {
            list = new List<int>(6);
            buckets[key] = list;
        }
        list.Add(faceIdx);
    }

    private static StandardMaterial3D BuildEnhancedMaterial(string assetId, Texture2D? albedoTex)
    {
        (float metallic, float roughness, float specular, bool doubleSided) = assetId switch
        {
            BogIronWarhammer or SoturiWarriorApose or VornaIronAntleredWarden => (0.36f, 0.48f, 0.62f, assetId != BogIronWarhammer),
            SmithyHornedAnvil or VikingShieldAndAxe or DraugrFrostChampion or VornaWardenV2Sharp => (0.38f, 0.46f, 0.62f, true),
            ClassStrongbox => (0.28f, 0.54f, 0.55f, false),
            RunicTreasureCache or JoulupukkiCarvedSleigh or BarrelOakV2 or KultajokiGoldSluice => (0.22f, 0.56f, 0.50f, false),
            LaplandCandleSpruce => (0.0f, 0.86f, 0.25f, true),
            SeitaRunestone => (0.08f, 0.78f, 0.40f, false),
            CursedAntlerCairn or GraniteWaystoneArch => (0.08f, 0.76f, 0.42f, true),
            FrozenVikingDrakkar or RovakylaVillageWell => (0.10f, 0.72f, 0.42f, true),
            FrostGiant or BarrowWight => (0.34f, 0.50f, 0.60f, true),
            Remorhaz => (0.24f, 0.40f, 0.68f, true),
            IceMephit or YoungWhiteDragon => (0.15f, 0.44f, 0.62f, true),
            Banshee or FrostTroll => (0.07f, 0.66f, 0.46f, true),
            WinterWolf or Owlbear or AbominableYeti => (0.02f, 0.85f, 0.32f, true),
            RevenantKnight or WraithReaper => (0.36f, 0.46f, 0.62f, true),
            WillOWisp => (0.30f, 0.42f, 0.64f, true),
            IceDevil => (0.20f, 0.38f, 0.68f, true),
            SkeletonWarrior or GhoulStalker => (0.12f, 0.68f, 0.45f, true),
            TwigBlight or NeedleBlight or VineBlight or GreenHag or FrostTreant => (0.04f, 0.84f, 0.34f, true),
            DireTimberWolf or KontioGrizzlyBear or AhmaWolverine or SaberToothedTiger or ArcticMammoth => (0.02f, 0.85f, 0.32f, true),
            GiantElk or WerewolfBerserker or Manticore => (0.05f, 0.78f, 0.38f, true),
            WerebearGuardian => (0.14f, 0.72f, 0.44f, true),
            _ => (0.10f, 0.72f, 0.42f, false)
        };

        var mat = new StandardMaterial3D
        {
            AlbedoTexture = albedoTex,
            Metallic = metallic,
            Roughness = roughness,
            MetallicSpecular = specular,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back
        };

        if (RenderingServer.GetRenderingDevice() != null && albedoTex is not null)
        {
            ApplyProceduralEmissionMask(assetId, albedoTex, mat);
        }

        return mat;
    }

    /// <summary>
    /// Attaches carved emissive Elder-rune inlays flush along the four faces of the
    /// <see cref="SeitaRunestone"/> monolith so its runes glow vividly from every angle.
    /// </summary>
    public static Node3D AttachSeitaRuneGlyphs(Node3D parent, Color glowColor, float energyMultiplier = 1.65f)
    {
        var runeRoot = new Node3D { Name = "SeitaRuneGlyphInlays" };
        parent.AddChild(runeRoot);

        var glyphMat = new StandardMaterial3D
        {
            AlbedoColor = glowColor,
            EmissionEnabled = true,
            Emission = glowColor,
            EmissionEnergyMultiplier = energyMultiplier,
            Roughness = 0.22f
        };

        void AddStrip(Vector3 size, Vector3 pos, Vector3 rot)
        {
            runeRoot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = glyphMat,
                Position = pos,
                Rotation = rot
            });
        }

        // Front (+Z) and back (-Z) primary Elder-rune monolith inscriptions.
        foreach (float faceZ in new[] { 0.224f, -0.194f })
        {
            AddStrip(new Vector3(0.036f, 1.18f, 0.018f), new Vector3(-0.01f, 1.42f, faceZ), Vector3.Zero);
            AddStrip(new Vector3(0.18f, 0.032f, 0.018f), new Vector3(-0.01f, 1.82f, faceZ), new Vector3(0f, 0f, 0.58f));
            AddStrip(new Vector3(0.18f, 0.032f, 0.018f), new Vector3(-0.01f, 1.82f, faceZ), new Vector3(0f, 0f, -0.58f));
            AddStrip(new Vector3(0.15f, 0.032f, 0.018f), new Vector3(-0.01f, 1.44f, faceZ), new Vector3(0f, 0f, 0.62f));
            AddStrip(new Vector3(0.15f, 0.032f, 0.018f), new Vector3(-0.01f, 1.44f, faceZ), new Vector3(0f, 0f, -0.62f));
            AddStrip(new Vector3(0.16f, 0.030f, 0.018f), new Vector3(-0.01f, 1.06f, faceZ), new Vector3(0f, 0f, 0.52f));
        }

        // Left (-X) and right (+X) narrow side rune staves.
        foreach (float sideX in new[] { -0.216f, 0.197f })
        {
            AddStrip(new Vector3(0.018f, 0.86f, 0.032f), new Vector3(sideX, 1.42f, 0.015f), Vector3.Zero);
            AddStrip(new Vector3(0.018f, 0.030f, 0.14f), new Vector3(sideX, 1.56f, 0.015f), new Vector3(0.55f, 0f, 0f));
        }

        return runeRoot;
    }

    private static void ApplyProceduralEmissionMask(string assetId, Texture2D albedoTex, StandardMaterial3D mat)
    {
        bool isCyanRuneAsset = assetId is SeitaRunestone or BogIronWarhammer or VornaIronAntleredWarden
            or RunicTreasureCache or GraniteWaystoneArch or DraugrFrostChampion or VornaWardenV2Sharp
            or WraithReaper;
        bool isRedRuneAsset = assetId is CursedAntlerCairn or NeedleBlight or FrostTreant;
        bool isWarmGlowAsset = assetId is HirsiLogCabin or Remorhaz;
        bool isVioletWispAsset = assetId == WillOWisp;
        if (!isCyanRuneAsset && !isRedRuneAsset && !isWarmGlowAsset && !isVioletWispAsset)
        {
            return;
        }

        using Image? rawImg = albedoTex.GetImage();
        if (rawImg is null || rawImg.IsEmpty())
        {
            return;
        }

        using Image workImg = (Image)rawImg.Duplicate();
        if (workImg.IsCompressed())
        {
            workImg.Decompress();
        }
        workImg.Resize(256, 256, Image.Interpolation.Bilinear);

        using Image emisImg = Image.CreateEmpty(256, 256, false, Image.Format.Rgb8);
        bool anyGlow = false;

        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                Color c = workImg.GetPixel(x, y);
                if (isCyanRuneAsset)
                {
                    float minGb = MathF.Min(c.G, c.B);
                    if (c.B > 0.52f && c.G > 0.46f && (minGb - c.R) > 0.24f)
                    {
                        emisImg.SetPixel(x, y, new Color(c.R * 0.25f, MathF.Min(1f, c.G * 1.05f), MathF.Min(1f, c.B * 1.10f)));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (isRedRuneAsset)
                {
                    if (c.R > 0.45f && c.G < 0.25f && c.B < 0.25f && (c.R - MathF.Max(c.G, c.B)) > 0.22f)
                    {
                        emisImg.SetPixel(x, y, new Color(1.0f, 0.16f, 0.14f));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (isVioletWispAsset)
                {
                    if (c.B > 0.48f && c.R > 0.32f && (c.B - c.G) > 0.16f)
                    {
                        emisImg.SetPixel(x, y, new Color(MathF.Min(1f, c.R * 1.15f), c.G * 0.35f, MathF.Min(1f, c.B * 1.15f)));
                        anyGlow = true;
                        continue;
                    }
                }
                else if (c.R > 0.62f && c.G > 0.32f && c.B < 0.32f && (c.R - c.B) > 0.32f)
                {
                    emisImg.SetPixel(x, y, new Color(1.0f, 0.68f, 0.26f));
                    anyGlow = true;
                    continue;
                }

                emisImg.SetPixel(x, y, Colors.Black);
            }
        }

        if (anyGlow)
        {
            mat.EmissionEnabled = true;
            mat.EmissionTexture = ImageTexture.CreateFromImage(emisImg);
            mat.EmissionEnergyMultiplier = isRedRuneAsset ? 1.85f : isVioletWispAsset ? 1.75f : isCyanRuneAsset ? 1.55f : (assetId == Remorhaz ? 1.65f : 1.50f);
        }
    }
}
