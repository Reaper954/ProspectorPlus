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

[assembly:AssemblyVersion("4.2.5.0")]
[assembly:AssemblyFileVersion("4.2.5.0")]
[assembly:AssemblyTitle("Prospector Plus")]
[assembly:AssemblyCompany("Reaper954")]
[assembly:MelonInfo(typeof(ProspectorPlus), "Prospector Plus", "4.2.5", "Reaper954")]

public sealed partial class ProspectorPlus : MelonMod
{
    internal static ProspectorPlus Instance;
    internal const ushort StationId = 4819;
    internal const string Asset = "RichMiningStation";
    MelonPreferences_Category prefs;
    MelonPreferences_Entry<int>[] values = new MelonPreferences_Entry<int>[8];
    static readonly FieldInfo readerField =
        AccessTools.Field(typeof(TrackedPlayerServer), "_networkInventoryReader");
    PlayersServerTracker tracker;
    PartInteraction station;
    const string Owner = "prospectorplus.station";
    bool inWorld, open, freeUpgrades;
    float freeNoticeUntil;
    string PriceModeLabel { get { return freeUpgrades ? "Free upgrades" : "Paid upgrades"; } }
    int iron = -1, glass = -1;
    float refresh;
    void Tune()
    {
        LaserTuning.SetRange(Owner, inWorld ? MiningTree.Range(LaserTuning.BaseLength) : 1f);
        if (LaserTuning.SpeedAvailable)
            LaserTuning.SetSpeed(Owner, inWorld ? MiningTree.Speed() : 1f);
    }
    void WorldChanged(bool entered)
    {
        inWorld = entered;
        if (!entered)
        {
            Close();
            tracker = null;
            MiningTree.EndSession();
        }
        Tune();
    }
    void RefreshInventory()
    {
        refresh = Time.unscaledTime + 0.25f;
        iron = glass = -1;
        var p = LocalPlayer();
        if (p == null || readerField == null)
            return;
        var reader = readerField.GetValue(p) as PlayerNetworkInventoryReader;
        if (reader == null)
            return;
        iron = reader.GetItemQuantity(101);
        glass = reader.GetItemQuantity(102);
    }
    int selected;
    float nextBuy;
    string note = "";
    public override void OnInitializeMelon()
    {
        Instance = this;
        prefs = MelonPreferences.CreateCategory("RichMiningTree");
        string[] names = { "Speed", "Yield", "Reach", "Stack" };
        for (int b = 0; b < 4; b++)
        {
            values[b] = prefs.CreateEntry<int>(names[b] + "Unlocked", MiningTree.start[b]);
            values[b + 4] = prefs.CreateEntry<int>(names[b] + "Selected", MiningTree.start[b]);
            MiningTree.unlocked[b] =
                Math.Max(MiningTree.start[b], Math.Min(MiningTree.max[b], values[b].Value));
            MiningTree.active[b] =
                b == 3 ? MiningTree.unlocked[b]
                       : Math.Max(MiningTree.start[b], Math.Min(MiningTree.unlocked[b], values[b + 4].Value));
        }
        RecycleGuard.EnsurePatched();
        if (!LaserTuning.SpeedAvailable)
            LoggerInstance.Warning("SDModKit did not find the handheld mining laser.");
        CustomParts.Register(new CustomPartDefinition { Id = StationId, Name = Asset, Donor = "ResearchTable",
                                                        BuildMenuAfter = "ResearchTable", AutoFinish = false,
                                                        Configure = Configure });
        CustomParts.PartsReady += Unlock;
        LoggerInstance.Msg("Mining station registered. Use the station in the Parts build menu.");
    }
    void Save()
    {
        for (int b = 0; b < 4; b++)
        {
            values[b].Value = MiningTree.unlocked[b];
            values[b + 4].Value = MiningTree.active[b];
        }
        Tune();
        try
        {
            prefs.SaveToFile(false);
        }
        catch (Exception ex)
        {
            note = "Could not save upgrades. See log.";
            LoggerInstance.Error(ex.ToString());
        }
    }
    internal void Open(PartInteraction source)
    {
        if (open || ModalInput.Held)
            return;
        station = source;
        Tab(selected);
        note = "";
        tracker = UnityEngine.Object.FindAnyObjectByType<PlayersServerTracker>();
        ModalInput.Capture();
        open = true;
        refresh = 0;
        iron = glass = -1;
    }
    void Close()
    {
        if (open)
        {
            open = false;
            station = null;
            ModalInput.Release();
        }
    }
    public override void OnLateUpdate()
    {
        if (open)
            ModalInput.Hold();
    }
    public override void OnUpdate()
    {
        bool now = GameRefs.InWorld;
        if (now != inWorld)
            WorldChanged(now);
        var k = Keyboard.current;
        if (inWorld && k != null && k.f2Key.wasPressedThisFrame && FishNet.InstanceFinder.IsHostStarted)
        {
            freeUpgrades = !freeUpgrades;
            freeNoticeUntil = Time.unscaledTime + 3f;
            note = "";
            LoggerInstance.Msg("F2 switched Prospector Plus to " + PriceModeLabel.ToLowerInvariant() + ".");
        }
        if (!open)
            return;
        if (Time.unscaledTime >= refresh)
            RefreshInventory();
        if (station == null || !station.gameObject.activeInHierarchy)
        {
            Close();
            return;
        }
        if (k == null)
            return;
        if (k.upArrowKey.wasPressedThisFrame)
            Tab((selected + 3) % 4);
        if (k.downArrowKey.wasPressedThisFrame)
            Tab((selected + 1) % 4);
        if (k.leftArrowKey.wasPressedThisFrame)
            Choose(MiningTree.active[selected] - 1);
        if (k.rightArrowKey.wasPressedThisFrame)
            Choose(MiningTree.active[selected] + 1);
    }
    void Tab(int b)
    {
        selected = b;
        target = Math.Min(MiningTree.max[b], MiningTree.unlocked[b] + 1);
        note = "";
    }
    void Choose(int n)
    {
        if (selected == 3 || n < MiningTree.start[selected] || n > MiningTree.unlocked[selected])
            return;
        target = MiningTree.active[selected] = n;
        note = "";
        Save();
    }
    TrackedPlayerServer LocalPlayer()
    {
        if (!FishNet.InstanceFinder.IsHostStarted || tracker == null)
            return null;
        var conn = FishNet.InstanceFinder.ClientManager.Connection;
        if (conn != null)
            foreach (var player in tracker.ActivePlayers)
                if (player.ConnectionId == conn.ClientId)
                    return player;
        return null;
    }
    void Purchase(int b)
    {
        if (Time.unscaledTime < nextBuy)
            return;
        nextBuy = Time.unscaledTime + 0.7f;
        var p = LocalPlayer();
        if (p == null)
        {
            note = "Only the local host can purchase upgrades.";
            return;
        }
        int next = MiningTree.unlocked[b] + 1;
        if (freeUpgrades)
        {
            if (MiningTree.UnlockFree(b, next, out note))
                Save();
            LoggerInstance.Msg(note);
            return;
        }
        var reader = readerField == null ? null : readerField.GetValue(p) as PlayerNetworkInventoryReader;
        if (reader == null)
        {
            note = "Inventory unavailable. No payment taken.";
            return;
        }
        if (MiningTree.Buy(b, next, reader.GetItemQuantity, p.RemoveItemsFromInventory,
                           p.AddItemsToInventory, out note))
            Save();
        refresh = 0;
        LoggerInstance.Msg(note);
    }
}
