// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;

public sealed partial class ProspectorPlus
{
    const int Width = 1440, Height = 810;
    static readonly Color white = Color.white, blue = new Color32(90, 194, 244, 255),
                          muted = new Color32(190, 207, 217, 255), amber = new Color32(255, 198, 108, 255),
                          dark = new Color32(9, 26, 35, 218), panel = new Color32(15, 44, 61, 240),
                          rail = new Color32(61, 89, 103, 255), bright = new Color32(36, 126, 177, 255),
                          grey = new Color32(78, 84, 89, 244), metal = new Color32(143, 153, 157, 255);
    static readonly int[] Tops = { 92, 223, 427, 558 };
    static readonly string[] Hints = { "Cut through rocks faster with the handheld laser.",
                                       "Half units carry over to the next drop of the same material.",
                                       "Mine rocks from farther away with the handheld laser.",
                                       "Stack capacity always uses the highest tier you own." };
    int target;
    GUIStyle label;
    static void Fill(Rect r, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = white;
    }
    void Text(Rect r, string value, int size, Color color, bool center = false)
    {
        label.fontSize = size;
        label.normal.textColor = color;
        label.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        GUI.Label(r, value, label);
    }
    static bool Over(Rect r)
    {
        return r.Contains(Event.current.mousePosition);
    }
    static bool Click(Rect r)
    {
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    static void Box(Rect r, Color border, Color body, int edge = 2)
    {
        Fill(r, border);
        Fill(new Rect(r.x + edge, r.y + edge, r.width - edge * 2, r.height - edge * 2), body);
    }
    // All icon parts share the menu's coordinate space, including at fractional UI scales.
    static void Icon(int b, float x, float y, Color c)
    {
        if (b == 0)
        {
            for (int i = 0; i < 3; i++)
                for (int j = -3; j <= 3; j++)
                    Fill(new Rect(x + i * 10 + 7 - 2 * Math.Abs(j), y + 10 + 3 * j, 5, 3), c);
        }
        else if (b == 1)
        {
            for (int i = 0; i < 3; i++)
                Fill(new Rect(x + 2 + 9 * i, y + 14 - i * 6, 6, 9 + i * 6), c);
        }
        else if (b == 2)
        {
            Box(new Rect(x + 5, y + 3, 18, 18), c, panel);
            Fill(new Rect(x, y + 11, 28, 3), c);
            Fill(new Rect(x + 13, y, 3, 25), c);
        }
        else
        {
            for (int i = 0; i < 3; i++)
                Fill(new Rect(x + 2, y + 2 + i * 8, 24, 5), c);
        }
    }
    bool Button(Rect r, string title, bool enabled)
    {
        bool hot = enabled && Over(r);
        Box(r, hot ? blue : enabled ? bright : rail, hot ? bright : panel);
        Text(r, title, 18, enabled ? white : muted, true);
        return Click(r) && enabled;
    }
    static void Link(int x, int y, int direction, Color c)
    {
        // Arrowhead ends at the receiving tile.
        Fill(new Rect(direction > 0 ? x - 32 : x, y - 1, 32, 2), c);
        for (int i = 0; i < 4; i++)
            Fill(new Rect(direction > 0 ? x - 2 * i - 2 : x + 2 * i, y - i - 1, 2, 2 * i + 2), c);
    }
    void Branch(int b)
    {
        int top = Tops[b], first = MiningTree.start[b], level = MiningTree.unlocked[b],
            last = MiningTree.max[b];
        var heading = new Rect(49, top, 944, 35);
        if (selected == b || Over(heading))
            Fill(heading, panel);
        Icon(b, 58, top + 5, selected == b ? blue : muted);
        Text(new Rect(100, top, 200, 35), MiningTree.Names[b], 19, white);
        Text(new Rect(303, top, 180, 35), "Active   " + MiningTree.Label(b, MiningTree.active[b]), 16, blue);
        Text(new Rect(805, top, 185, 35), (level - first + 1) + " / " + (last - first + 1) + " unlocked", 15,
             muted, true);
        Fill(new Rect(510, top + 16, 270, 4), rail);
        Fill(new Rect(510, top + 16, 270f * (level - first + 1) / (last - first + 1), 4), blue);
        if (Click(heading))
            Tab(b);
        for (int n = first; n <= last; n++)
        {
            int i = n - first, row = i / 9, col = row == 0 ? i : 17 - i;
            int x = 69 + 104 * col, y = top + 46 + row * 74;
            var r = new Rect(x, y, 72, 56);
            bool owned = n <= level, active = n == MiningTree.active[b], next = n == level + 1;
            Color wire = owned ? blue : metal;
            if (i == 9)
            {
                Fill(new Rect(x + 35, y - 18, 2, 18), wire);
                for (int j = 0; j < 4; j++)
                    Fill(new Rect(x + 35 - j, y - 2 * j - 2, 2 + j * 2, 2), wire);
            }
            else if (i > 0)
                Link(row == 0 ? x : x + 72, y + 28, row == 0 ? 1 : -1, wire);
            bool focus = b == selected && n == target;
            if (focus)
                Fill(new Rect(x - 4, y - 4, 80, 64), white);
            Box(r,
                Over(r)          ? white
                : active || next ? blue
                : owned          ? bright
                                 : metal,
                active          ? bright
                : owned || next ? panel
                                : grey);
            Text(r, MiningTree.Label(b, n), 18, owned ? white : next ? blue : muted, true);
            if (next)
            {
                Fill(new Rect(x + 56, y + 10, 10, 2), blue);
                Fill(new Rect(x + 60, y + 6, 2, 10), blue);
            }
            if (active)
                Fill(new Rect(x + 14, y + 48, 44, 3), white);
            if (Click(r))
            {
                Tab(b);
                target = n;
            }
        }
    }
    void Details()
    {
        int b = selected, n = target, level = MiningTree.unlocked[b];
        bool owned = n <= level, active = MiningTree.active[b] == n, next = n == level + 1;
        Fill(new Rect(1054, 76, 370, 718), dark);
        Fill(new Rect(1054, 76, 84, 5), metal);
        Fill(new Rect(1054, 76, 5, 84), metal);
        Fill(new Rect(1340, 789, 84, 5), metal);
        Fill(new Rect(1419, 710, 5, 84), metal);
        Fill(new Rect(1078, 104, 55, 55), panel);
        Icon(b, 1091, 119, blue);
        Text(new Rect(1146, 100, 263, 36), MiningTree.Names[b], 24, blue);
        Text(new Rect(1146, 135, 260, 26), "Prospector Plus", 16, muted);
        string state = active  ? "Active"
                       : owned ? "Unlocked"
                       : next  ? "Prerequisites met"
                               : "Requires " + MiningTree.Label(b, n - 1);
        Text(new Rect(1079, 184, 320, 32), state, 18, owned || next ? blue : amber);
        Text(new Rect(1079, 240, 320, 26), "Effect", 16, muted);
        Text(new Rect(1079, 268, 320, 58), MiningTree.Effect(b, n), 20, white);
        Text(new Rect(1079, 332, 320, 68), Hints[b], 16, muted);
        bool ready = freeUpgrades ? LocalPlayer() != null : iron >= 0;
        if (!owned && freeUpgrades)
            Text(new Rect(1079, 427, 320, 29), "Free  /  F2 to restore prices", 18, blue);
        else if (!owned)
        {
            Text(new Rect(1079, 427, 320, 29), "Cost", 18, white);
            int y = 469;
            foreach (var cost in MiningTree.Price(b, n))
            {
                int have = cost.ItemId == 101 ? iron : glass;
                bool enough = have >= cost.Quantity;
                ready &= enough;
                Text(new Rect(1080, y, 130, 28), cost.ItemId == 101 ? "Iron" : "Glass", 17, white);
                Text(new Rect(1245, y, 152, 28), (have < 0 ? "?" : have.ToString()) + " / " + cost.Quantity,
                     17, enough ? blue : amber, true);
                Fill(new Rect(1080, y + 31, 316, 4), rail);
                if (have > 0)
                    Fill(new Rect(1080, y + 31, 316 * Math.Min(1f, (float)have / cost.Quantity), 4), blue);
                y += 54;
            }
        }
        string message = note;
        if (message == "" && !owned && next && !ready)
            message = freeUpgrades || iron < 0 ? "Only the local host can buy upgrades." : "More materials needed.";
        Text(new Rect(1079, 589, 320, 108), message, 16, white);
        bool canActivate = owned && !active && b != 3;
        string title = active        ? "Active"
                       : canActivate ? "Activate"
                       : owned       ? "Permanent"
                       : next        ? (freeUpgrades ? "Unlock free" : "Upgrade")
                                     : "Locked";
        if (Button(new Rect(1114, 721, 250, 48), title, canActivate || (next && ready)))
        {
            if (canActivate)
                Choose(n);
            else
                Purchase(b);
        }
    }
    void DrawMenu()
    {
        Fill(new Rect(16, 14, 1408, 50), panel);
        Fill(new Rect(16, 63, 1408, 2), bright);
        Text(new Rect(27, 14, 520, 50), "Prospector Plus", 28, white);
        Text(new Rect(1044, 14, 270, 50), PriceModeLabel + "  /  F2", 16, freeUpgrades ? blue : muted, true);
        if (Button(new Rect(1332, 21, 82, 37), "Close", true))
        {
            Close();
            return;
        }
        Fill(new Rect(16, 76, 1026, 718), dark);
        for (int i = 0; i < 2; i++)
        {
            Fill(new Rect(16, 76 + 712 * i, 1026, 6), metal);
            Fill(new Rect(16 + 1020 * i, 76, 6, 718), metal);
        }
        for (int b = 0; b < 4; b++)
            Branch(b);
        Text(new Rect(50, 743, 948, 34), "Select a tier to inspect it.   +   marks the next upgrade.", 16,
             muted, true);
        Details();
    }
    public override void OnGUI()
    {
        bool showPriceNotice = inWorld && Time.unscaledTime < freeNoticeUntil;
        if (!open && !showPriceNotice)
            return;
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label) { wordWrap = true };
            foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (font.dynamic && font.name.IndexOf("Anta", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    label.font = font;
                    break;
                }
            }
        }
        var matrix = GUI.matrix;
        var color = GUI.color;
        int depth = GUI.depth;
        float scale = Math.Min((float)Screen.width / Width, (float)Screen.height / Height);
        try
        {
            GUI.color = white;
            GUI.depth = -900;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - Width * scale) / 2, (Screen.height - Height * scale) / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            if (open)
                DrawMenu();
            else
            {
                var notice = new Rect(548, 30, 344, 46);
                Box(notice, freeUpgrades ? blue : rail, panel);
                Text(notice, PriceModeLabel + "  /  F2", 20, white, true);
            }
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = color;
            GUI.depth = depth;
        }
    }
}
