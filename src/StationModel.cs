// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Reaper954
using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using MelonLoader;
using HarmonyLib;
using Items.Model;
using Planets.Objects;
using Players;
using Players.Services;
using Players.Inventory;
using Players.Network;
using UnityEngine;
using UnityEngine.InputSystem;
using Ships.Interface.Settings;
using Ships.Parts.Common;
using Research.Interface.Values;
using SDModKit.Game;
using SDModKit.UI;
public sealed partial class ProspectorPlus
{
    static void Configure(PartSettings settings, GameObject obj)
    {
        settings.fullLabel = "Mining Upgrade Station";
        settings.description = "Interact to improve laser speed, yield, beam reach and material stacks.";
        settings.localizedDescription = null;
        var iron = ItemCatalog.ById(101);
        if (iron != null)
            AccessTools.Field(typeof(PartSettings), "buildingCost")
                .SetValue(settings, new List<ItemInstance> { new ItemInstance(iron, 10) });
        else
            MelonLogger.Warning("Station uses the research table build cost. Iron settings unavailable.");
        // Keep the Research Table's cloned interaction range and native targeting.
        var interactions = obj.GetComponentsInChildren<PartInteraction>(true);
        foreach (var part in interactions)
            part.gameObject.AddComponent<MiningStationMarker>();
        try
        {
            ReplaceVisual(obj);
        }
        catch (Exception ex)
        {
            MelonLogger.Error(ex.ToString());
        }
        MelonLogger.Msg("Mining station prepared with " + interactions.Length + " interaction points.");
        foreach (var part in interactions)
            MelonLogger.Msg("Research Table interaction distance: " + part.DetectionDistance + " m");
    }
    static Mesh model;
    static Material surface;
    static Mesh ReadModel()
    {
        using (var stream = typeof(ProspectorPlus).Assembly.GetManifestResourceStream("mesh.bin")) using (
            var reader = new System.IO.BinaryReader(stream))
        {
            int n = reader.ReadInt32(), m = reader.ReadInt32();
            var v = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            var indices = new int[m];
            for (int j = 0; j < n; j++)
                v[j] = new Vector3(-reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int j = 0; j < n; j++)
                normals[j] = new Vector3(-reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int j = 0; j < n; j++)
                uv[j] = new Vector2(reader.ReadSingle(), 1 - reader.ReadSingle());
            for (int j = 0; j < m; j += 3)
            {
                indices[j] = reader.ReadInt32();
                indices[j + 2] = reader.ReadInt32();
                indices[j + 1] = reader.ReadInt32();
            }
            var mesh = new Mesh();
            mesh.name = "Prospector Plus console";
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.vertices = v;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
    static void ReplaceVisual(GameObject obj)
    {
        // The game clones just IShipPartVisual.GameObject, not the whole interactive prefab.
        var visual = obj.GetComponentInChildren<Ships.Parts.Common.Model.Reactions.IShipPartVisual>(true);
        if (visual == null || visual.GameObject == null)
            throw new Exception("Using native model: missing station visual");
        var mount = visual.GameObject.transform;
        var old = mount.GetComponentsInChildren<MeshRenderer>(true);
        Bounds bounds = new Bounds();
        bool started = false;
        Material fallback = null;
        foreach (var r in old)
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;
            if (fallback == null && r.sharedMaterial != null)
                fallback = r.sharedMaterial;
            var box = filter.sharedMesh.bounds;
            var local = obj.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = local.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                                                           (i & 2) == 0 ? box.min.y : box.max.y,
                                                           (i & 4) == 0 ? box.min.z : box.max.z));
                if (!started)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    started = true;
                }
                else
                    bounds.Encapsulate(p);
            }
        }
        if (!started || bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
            throw new Exception("No research table bounds");
        if (model == null)
            model = ReadModel();
        if (surface == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null && !shader.isSupported)
                shader = null;
            if (shader == null && fallback == null)
                throw new Exception("Missing station material");
            var mat = shader != null ? new Material(shader) : new Material(fallback);
            var tex = Texture("console.png");
            mat.name = "Prospector Plus enamel";
            mat.hideFlags = HideFlags.HideAndDontSave;
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap"))
                mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", 0.04f);
            if (mat.HasProperty("_Cull"))
                mat.SetFloat("_Cull", 0);
            // The native demolish highlight sets emission to red and clears it back to black.
            if (mat.HasProperty("_EmissionColor"))
            {
                if (mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", Texture2D.whiteTexture);
                mat.SetColor("_EmissionColor", Color.black);
                mat.EnableKeyword("_EMISSION");
            }
            surface = mat;
        }
        var size = model.bounds.size;
        // Use the original model proportions at the Research Table height.
        float scale = bounds.size.y / size.y;
        if (!(scale > 0f) || float.IsInfinity(scale))
            throw new Exception("Using native model: invalid console scale");
        var root = new GameObject("Ore analysis console");
        root.transform.SetParent(obj.transform, false);
        root.layer = mount.gameObject.layer;
        root.transform.localScale = Vector3.one * scale;
        root.transform.localPosition =
            new Vector3(0f, bounds.min.y, 0f) -
            new Vector3(model.bounds.center.x, model.bounds.min.y, model.bounds.center.z) * scale;
        // Preserve the placement computed in part space, including the base height.
        if (mount != obj.transform)
            root.transform.SetParent(mount, true);
        if (root.transform.parent != mount)
            throw new Exception("Using native model: invalid console transform");
        root.AddComponent<MeshFilter>().sharedMesh = model;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = surface;
        if (surface.shader == null || !surface.shader.isSupported)
        {
            renderer.enabled = false;
            throw new Exception("Using native model: unsupported console shader");
        }
        renderer.renderingLayerMask = old[0].renderingLayerMask;
        root.layer = old[0].gameObject.layer;
        foreach (var r in old)
        {
            r.enabled = false;
            r.forceRenderingOff = true;
        }
        MelonLogger.Msg("Console attached to " + mount.name + " with a centered " +
                        (size.x * scale).ToString("F3") + " x " + (size.z * scale).ToString("F3") +
                        " m footprint and height " + (size.y * scale).ToString("F3") +
                        " m (Research Table: " + bounds.size.y.ToString("F3") + " m).");
    }
    static byte[] ReadAsset(string name)
    {
        using (var stream = typeof(ProspectorPlus).Assembly.GetManifestResourceStream(name)) using (
            var reader = new System.IO.BinaryReader(stream)) return reader.ReadBytes((int)stream.Length);
    }
    static Texture2D Texture(string name)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        if (!ImageConversion.LoadImage(tex, ReadAsset(name), true))
            throw new Exception("Invalid texture " + name);
        tex.name = name;
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.filterMode = FilterMode.Trilinear;
        return tex;
    }
    static void Unlock()
    {
        var part = CustomParts.Get(StationId);
        if (part == null)
            return;
        foreach (var r in Resources.FindObjectsOfTypeAll<ResearchSettings>())
        {
            if (r.id != 0 || r.unlockedParts == null ||
                !Array.Exists(r.unlockedParts, x => x != null && x.id == 22))
                continue;
            if (Array.Exists(r.unlockedParts, x => x != null && x.id == StationId))
                continue;
            var list = new List<PartSettings>(r.unlockedParts);
            list.Add(part);
            r.unlockedParts = list.ToArray();
            MelonLogger.Msg("Mining station added to Starting Parts.");
        }
    }
}
[HarmonyPatch]
internal static class StationVisualCheck
{
    static bool seenPreview, seenPlaced;
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Ships.Visuals.ShipPartInstancer), "InstantiatePartVisuals");
        yield return AccessTools.Method(typeof(Ships.Visuals.ShipPartInstancer), "InstantiatePartPreview");
    }
    static void Postfix(PartSettings __0, GameObject __result, MethodBase __originalMethod)
    {
        if (__0 == null || __0.id != ProspectorPlus.StationId || __result == null)
            return;
        var child = __result.transform.Find("Ore analysis console");
        var mesh = child == null ? null : child.GetComponent<MeshFilter>();
        var renderer = child == null ? null : child.GetComponent<MeshRenderer>();
        bool preview = __originalMethod.Name == "InstantiatePartPreview";
        bool valid = mesh != null && mesh.sharedMesh != null && renderer != null &&
                     renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null &&
                     renderer.sharedMaterial.shader.isSupported;
        if (valid)
        {
            child.gameObject.SetActive(true);
            renderer.forceRenderingOff = false;
            renderer.enabled = true;
        }
        else
        {
            if (renderer != null)
                renderer.enabled = false;
            foreach (var native in __result.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (native == renderer)
                    continue;
                native.forceRenderingOff = false;
                native.enabled = true;
            }
        }
        if (preview ? seenPreview : seenPlaced)
            return;
        if (preview)
            seenPreview = true;
        else
            seenPlaced = true;
        MelonLogger.Msg((preview ? "Station preview" : "Placed station") +
                        (valid ? " contains console mesh, vertices " + mesh.sharedMesh.vertexCount
                               : " using native model fallback"));
    }
}

public sealed class MiningStationMarker : MonoBehaviour
{
}
[HarmonyPatch(typeof(PartInteraction), "Interact")]
internal static class StationInteraction
{
    static bool Prefix(PartInteraction __instance, Players.Interface.Model.InteractionType __0,
                       ref bool __result)
    {
        if ((int)__0 != 0 || __instance.GetComponent<MiningStationMarker>() == null)
            return true;
        ProspectorPlus.Instance.Open(__instance);
        __result = true;
        return false;
    }
}
