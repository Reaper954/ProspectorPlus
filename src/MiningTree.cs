// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Reaper954
using System;
using System.Collections.Generic;
using Items.Model;
internal static class MiningTree
{
    internal static readonly string[] Names = { "Laser speed", "Material yield", "Beam reach", "Stack size" };
    internal static readonly int[] start = { 3, 3, 2, 0 }, max = { 10, 20, 10, 12 };
    internal static int[] unlocked = (int[])start.Clone(), active = (int[])start.Clone();
    static readonly HashSet<uint> halves = new HashSet<uint>();
    internal static int Capacity(int n)
    {
        return n == 12 ? 255 : 20 * (n + 1);
    }
    internal static string Label(int b, int n)
    {
        if (b == 3)
            return Capacity(n).ToString();
        if (b == 2)
            return (n * 5) + " m";
        return (n / 2) + (n % 2 == 0 ? "x" : ".5x");
    }
    internal static void EndSession()
    {
        halves.Clear();
    }
    internal static byte Drop(uint item, byte amount, bool recycling)
    {
        return recycling || amount == 0 ? amount : Yield(item, amount);
    }
    internal static float Speed()
    {
        return active[0] * 0.5f;
    }
    internal static float Range(float baseLength)
    {
        return baseLength > 0f ? active[2] * 5f / baseLength : 1f;
    }
    internal static string Effect(int b, int n)
    {
        string value = Label(b, n);
        switch (b)
        {
        case 0:
            return value + " cutting speed";
        case 1:
            return value + " ore per rock on average";
        case 2:
            return value + " handheld laser reach";
        default:
            return value + " items per material stack";
        }
    }
    internal static byte Yield(uint id, byte count)
    {
        int units = count * active[1];
        if (units >= 510)
            return 255;
        if ((units & 1) != 0 && !halves.Add(id))
        {
            halves.Remove(id);
            units++;
        }
        return (byte)(units / 2);
    }
    internal static ItemDrop[] Price(int b, int next)
    {
        int step = next - start[b];
        var cost = new List<ItemDrop>();
        cost.Add(new ItemDrop { ItemId = 101, Quantity = (byte)(5 * step) });
        if (step >= 6)
            cost.Add(new ItemDrop { ItemId = 102, Quantity = (byte)((step - 5) * 2) });
        return cost.ToArray();
    }
    internal static string Material(uint id)
    {
        return id == 101 ? "iron" : "glass";
    }
    internal static string Cost(int b, int next)
    {
        string line = "";
        foreach (var v in Price(b, next))
            line += (line == "" ? "" : "  +  ") + v.Quantity + " " + Material(v.ItemId);
        return line;
    }
    static bool IsNextTier(int branch, int tier)
    {
        return tier <= max[branch] && tier == unlocked[branch] + 1;
    }
    internal static bool UnlockFree(int branch, int tier, out string message)
    {
        if (!IsNextTier(branch, tier))
        {
            message = "Tier unavailable.";
            return false;
        }
        unlocked[branch] = active[branch] = tier;
        message = Names[branch] + " " + Label(branch, tier) + " unlocked for free.";
        return true;
    }
    internal static bool Buy(int b, int next, Func<uint, int> count, Action<IEnumerable<ItemDrop>> take,
                             Action<IEnumerable<ItemDrop>> refund, out string message)
    {
        message = "Tier unavailable.";
        if (!IsNextTier(b, next))
            return false;
        ItemDrop[] cost = Price(b, next);
        int[] before = new int[cost.Length];
        for (int i = 0; i < cost.Length; i++)
        {
            before[i] = count(cost[i].ItemId);
            if (before[i] < cost[i].Quantity)
            {
                message =
                    "Need " + (cost[i].Quantity - before[i]) + " more " + Material(cost[i].ItemId) + ".";
                return false;
            }
        }
        bool valid = true;
        try
        {
            take(cost);
        }
        catch (Exception ex)
        {
            valid = false;
            MelonLoader.MelonLogger.Error(ex.ToString());
        }
        string receipt = "";
        var returned = new List<ItemDrop>();
        for (int i = 0; i < cost.Length; i++)
        {
            uint id = cost[i].ItemId;
            int after = count(id), spent = before[i] - after;
            valid &= spent == cost[i].Quantity;
            receipt += (i == 0 ? "" : "    ") + Material(id) + " " + before[i] + " -> " + after + " (-" +
                       spent + ")";
            while (spent > 0)
            {
                int chunk = Math.Min(255, spent);
                returned.Add(new ItemDrop { ItemId = id, Quantity = (byte)chunk });
                spent -= chunk;
            }
        }
        if (!valid)
        {
            if (returned.Count > 0)
                refund(returned);
            message = "Charge mismatch. Purchase cancelled.";
            for (int i = 0; i < cost.Length; i++)
                if (count(cost[i].ItemId) != before[i])
                    message = "Refund incomplete. Check your inventory and mod log.";
            return false;
        }
        unlocked[b] = active[b] = next;
        message = Names[b] + " " + Label(b, next) + "   |   " + receipt;
        return true;
    }
}
