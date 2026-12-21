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
[HarmonyPatch]
internal static class StackPatch
{
    static readonly Type tx = AccessTools.Inner(typeof(PlayerInventoryTransactions), "InventoryTransaction");
    static readonly FieldInfo accessor = AccessTools.Field(tx, "_accessor");
    static readonly FieldInfo bag = AccessTools.Field(
        AccessTools.Inner(typeof(PlayerInventoryTransactions), "InventoryAccessor"), "_state");
    static readonly FieldInfo bar = AccessTools.Field(
        AccessTools.Inner(typeof(PlayerInventoryTransactions), "ToolBarAccessor"), "_state");
    static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(tx, "TryAddItem");
        yield return AccessTools.Method(typeof(PlayerInventoryTransactions), "MoveItem");
        yield return AccessTools.Method(typeof(PlayerInventoryTransactions), "MoveSplitItem");
    }
    static byte Limit(ItemSettings item, object destination)
    {
        byte original = item.maxStackSize;
        if (original <= 1 || item.isGas || item.isFluid || item.toolSettings != null ||
            MiningTree.active[3] == 0)
            return original;
        object slots = accessor.GetValue(destination);
        FieldInfo field = bag.DeclaringType.IsInstanceOfType(slots)   ? bag
                          : bar.DeclaringType.IsInstanceOfType(slots) ? bar
                                                                      : null;
        if (field == null)
            return original;
        var owner = field.GetValue(slots) as PlayerNetworkState;
        if (owner == null || !owner.IsHost)
            return original;
        return (byte)Math.Max((int)original, MiningTree.Capacity(MiningTree.active[3]));
    }
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                                                   MethodBase __originalMethod)
    {
        bool add = __originalMethod.Name == "TryAddItem";
        bool subtract = false;
        foreach (var ins in instructions)
        {
            FieldInfo f = ins.operand as FieldInfo;
            if (ins.opcode == OpCodes.Ldfld && f != null && f.Name == "maxStackSize" &&
                f.DeclaringType == typeof(ItemSettings))
            {
                // Destination transaction is local 1 in the two move methods.
                ins.opcode = add ? OpCodes.Ldarg_0 : OpCodes.Ldloc_1;
                ins.operand = null;
                yield return ins;
                yield return new CodeInstruction(OpCodes.Call,
                                                 AccessTools.Method(typeof(StackPatch), "Limit"));
                continue;
            }
            // Avoid a negative free-space count wrapping to a byte on an oversized stack.
            if (add && subtract && ins.opcode == OpCodes.Conv_U1)
            {
                yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                yield return new CodeInstruction(
                    OpCodes.Call,
                    AccessTools.Method(typeof(Math), "Max", new Type[] { typeof(int), typeof(int) }));
            }
            subtract = ins.opcode == OpCodes.Sub;
            yield return ins;
        }
    }
}
[HarmonyPatch(typeof(MinablePlanetObject), "GetItemDrop")]
internal static class MiningYieldPatch
{
    static void Postfix(ref ItemDrop __result)
    {
        __result.Quantity = MiningTree.Drop(__result.ItemId, __result.Quantity, RecycleGuard.Recycling);
    }
}
