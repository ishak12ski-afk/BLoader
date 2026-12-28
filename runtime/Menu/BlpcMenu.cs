// PC adaptation of tools/cheatbridge/bunny/CheatBridge.java. See BUNNY-LOADER-NOTICE.md.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace BlpcMenu;

public sealed class BlpcMenu : Mod { }

public sealed class MenuSystem : ModSystem
{
    static readonly Color Panel = new(63, 82, 151), Well = new(44, 58, 107), Edge = new(19, 22, 37),
        Button = new(82, 104, 182), Gold = new(233, 180, 58), Green = new(34, 168, 81), Dim = new(195, 203, 234);
    static readonly string[] Tabs = { "Силы", "Предметы", "NPC", "Баффы", "Моды" };
    static readonly int[][] Amounts = { Array.Empty<int>(), new[] {1,10,99,9999}, new[] {1,5,10,50}, new[] {1,5,15,60} };
    static readonly string[] Times = { "Рассвет", "Полдень", "Закат", "Полночь" };
    const int Width = 876, Height = 496;
    bool visible, typing, modOnly, freeze, noSpawns, pressed, leftHeld;
    KeyboardState previous;
    int tab, page, amount, statusTicks;
    List<int> found = new();
    string query = "", status = "";
    float scale;
    Point origin, mouse;
    internal bool NoSpawns => noSpawns && InWorld;
    static bool InWorld => !Main.dedServ && !Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer;

    public override void OnWorldUnload()
    {
        Close();
        freeze = noSpawns = modOnly = leftHeld = false;
        tab = page = statusTicks = 0;
        found.Clear();
        previous = default;
    }

    public override void ModifyTimeRate(ref double timeRate, ref double tileUpdateRate, ref double eventUpdateRate)
    {
        if (InWorld && freeze)
            timeRate = 0;
    }

    public override void PostUpdateInput()
    {
        if (!InWorld || !Main.hasFocus || Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.mapFullscreen)
        {
            if (visible) Close();
            previous = default;
            return;
        }
        KeyboardState keys = Keyboard.GetState();
        bool ctrl = keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
        if (ctrl && keys.IsKeyDown(Keys.L) && previous.IsKeyUp(Keys.L))
        {
            if (visible) Close();
            else if (!Main.blockInput)
            {
                visible = true;
                leftHeld = Main.mouseLeft;
                Refresh();
            }
        }
        if (visible && keys.IsKeyDown(Keys.Escape) && previous.IsKeyUp(Keys.Escape)) Close();
        if (typing && keys.IsKeyDown(Keys.Enter)) Focus(false);
        previous = keys;
        if (!visible) return;
        Main.LocalPlayer.mouseInterface = true;
        PlayerInput.LockVanillaMouseScroll("BlpcMenu");
        if (statusTicks > 0) statusTicks--;
    }

    void Focus(bool on)
    {
        if (typing == on) return;
        typing = on;
        Main.blockInput = on;
        if (on) Main.clrInput();
    }

    void Close()
    {
        Focus(false);
        visible = false;
    }

    void Refresh()
    {
        page = 0;
        if (tab is >= 1 and <= 3) found = Catalog.Find(tab, query, modOnly);
    }

    void Select(int index)
    {
        Focus(false);
        tab = index;
        query = "";
        modOnly = false;
        amount = statusTicks = 0;
        Refresh();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!visible || !InWorld) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer("BlpcMenu: Панель", Draw, InterfaceScaleType.UI));
    }

    Rectangle R(int x, int y, int w, int h) => new(origin.X + (int)(x*scale), origin.Y + (int)(y*scale),
        Math.Max(1,(int)(w*scale)), Math.Max(1,(int)(h*scale)));

    void Box(Rectangle r, Color fill, Color border)
    {
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, r, border);
        int inset = Math.Max(1,(int)(2*scale));
        r.Inflate(-inset, -inset);
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, r, fill);
    }

    void Label(Rectangle r, string text, Color color, float size = .82f, bool center = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        var font = FontAssets.MouseText.Value;
        float s = size * scale;
        int max = r.Width - (int)(16*scale);
        if (font.MeasureString(text).X * s > max)
        {
            while (text.Length > 1 && font.MeasureString(text + "...").X * s > max) text = text[..^1];
            text += "...";
        }
        var pos = new Vector2(center ? r.Center.X : r.X + 8*scale, r.Center.Y + 2*scale);
        Utils.DrawBorderString(Main.spriteBatch, text, pos, color, s, center ? .5f : 0f, .5f);
    }

    bool Hit(Rectangle r)
    {
        if (!pressed || !r.Contains(mouse)) return false;
        pressed = false;
        Main.mouseLeftRelease = false;
        return true;
    }

    bool Btn(Rectangle r, string text, bool on = false, bool selected = false)
    {
        bool hover = r.Contains(mouse);
        Color fill = on ? Green : Button;
        Box(r, hover ? Color.Lerp(fill, Color.White, .16f) : fill, hover || selected ? Gold : Edge);
        Label(r, text, selected ? Color.LightYellow : Color.White, .82f, true);
        return Hit(r);
    }

    bool Draw()
    {
        if (!InWorld || !visible) return true;
        float w = Main.screenWidth / Main.UIScale, h = Main.screenHeight / Main.UIScale;
        scale = Math.Min(1f, Math.Min((w-12)/Width, (h-12)/Height));
        if (scale < .25f) return true;
        origin = new Point((int)((w-Width*scale)/2), (int)((h-Height*scale)/2));
        mouse = new Point(Main.mouseX, Main.mouseY);
        pressed = Main.mouseLeft && !leftHeld;
        leftHeld = Main.mouseLeft;
        Main.LocalPlayer.mouseInterface = true;
        if (pressed && !R(154,55,334,38).Contains(mouse)) Focus(false);
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0,0,(int)w,(int)h), Color.Black * .52f);
        Box(R(0,0,Width,Height), Panel, Edge);
        Box(R(10,10,124,476), Well, Edge);
        Label(R(10,13,124,42), "BLPC", Gold, 1.15f, true);
        for (int i=0; i<Tabs.Length; ++i)
            if (Btn(R(18,65 + i*52,108,46), Tabs[i], false, i==tab)) Select(i);
        Label(R(10,396,124,36), "Ctrl + L", Dim, .82f, true);
        if (Btn(R(18,438,108,38), "Закрыть")) { Close(); return true; }
        Box(R(142,10,572,476), Well, Edge);
        Label(R(150,13,548,39), Tabs[tab], Gold, 1.02f);
        if (tab == 0) DrawPowers();
        else if (tab == 4) DrawMods();
        else DrawCatalog();
        DrawWorld();
        return true;
    }

    void DrawPowers()
    {
        for (int i=0; i<Powers.Labels.Count; i++)
        {
            var r = R(154 + i%2*277, 58 + i/2*49, 271, 43);
            if (Btn(r, Powers.Labels[i], Powers.Enabled(i))) Powers.Toggle(i);
        }
        if (Btn(R(154,412,548,42), "Выключить все силы"))
        {
            Powers.ResetAll();
            freeze = noSpawns = false;
        }
        Label(R(154,454,548,30), "Полёт управляется клавишами движения и прыжка", Dim, .72f, true);
    }

    void DrawWorld()
    {
        Box(R(722,10,144,476), Well, Edge);
        int minutes = (int)(Main.time/60 + (Main.dayTime ? 270 : 1170)) % 1440;
        Label(R(726,12,136,44), $"{minutes/60:00}:{minutes%60:00}", Gold, 1.1f, true);
        for (int i=0; i<4; i++)
        {
            if (!Btn(R(730,58+i*42,128,37), Times[i])) continue;
            Main.dayTime = i < 2;
            Main.time = i == 1 ? 27000 : i == 3 ? 16200 : 0;
        }
        if (Btn(R(730,236,128,40), "Стоп-время", freeze)) freeze = !freeze;
        if (Btn(R(730,282,128,40), "Дождь", Main.raining))
        {
            if (Main.raining) Main.StopRain(); else Main.StartRain();
        }
        bool wind = Math.Abs(Main.windSpeedTarget) > .4f;
        if (Btn(R(730,328,128,40), "Ветер", wind)) Main.windSpeedTarget = wind ? 0f : .8f;
        if (Btn(R(730,374,128,40), "Без спавна", noSpawns)) noSpawns = !noSpawns;
        if (Btn(R(730,436,128,40), "Лечение"))
        {
            var player = Main.LocalPlayer;
            if (!player.dead) { player.statLife = player.statLifeMax2; player.statMana = player.statManaMax2; }
        }
    }

    void DrawCatalog()
    {
        var search = R(154,55,334,38);
        if (Hit(search)) Focus(true);
        if (typing)
        {
            PlayerInput.WritingText = true;
            Main.instance.HandleIME();
            string input = Main.GetInputText(query).Replace("\n", "").Replace("\r", "");
            if (input.Length > 40) input = input[..40];
            if (input != query) { query = input; Refresh(); }
        }
        Box(search, Edge, typing ? Gold : Panel);
        Label(search, typing ? query + "|" : query.Length == 0 ? "Поиск по имени или ID" : query, typing ? Color.White : Dim);
        if (Btn(R(492,55,36,38), "X")) { query = ""; Refresh(); }
        if (Btn(R(532,55,170,38), "Только моды", modOnly)) { modOnly = !modOnly; Refresh(); }
        Label(R(150,99,152,35), tab == 3 ? "Минуты" : "Количество", Dim);
        for (int i=0; i<4; i++)
            if (Btn(R(306+i*100,99,96,35), Amounts[tab][i].ToString(), amount==i)) amount=i;
        const int rows = 6;
        Pages(found.Count, rows);
        if (found.Count == 0) Label(R(154,208,548,58), "Ничего не найдено", Dim, .92f, true);
        for (int i=0; i<rows && page*rows+i < found.Count; i++)
        {
            int id = found[page*rows+i], y = 142 + i*44;
            var row = R(154,y,548,40);
            bool hover = row.Contains(mouse);
            Box(row, hover ? Button : Panel, hover ? Gold : Edge);
            Catalog.DrawIcon(tab,id,R(161,y+4,32,32));
            Label(R(196,y,74,40), "#"+id, Dim,.72f);
            Label(R(266,y,326,40), Catalog.Name(tab,id), Color.White);
            Label(R(592,y,106,40), tab==1 ? "Выдать" : tab==2 ? "Призвать" : "Применить", Color.LightYellow,.76f,true);
            if (Hit(row))
            {
                status = Catalog.Give(tab,id,Amounts[tab][amount]);
                statusTicks = 180;
            }
        }
        Label(R(154,450,548,32), statusTicks > 0 ? status : $"Найдено объектов  {found.Count}", Dim,.76f,true);
    }

    void Pages(int count, int rows)
    {
        int last = Math.Max(0,(count-1)/rows);
        if (Btn(R(154,410,94,36), "Назад") || PlayerInput.ScrollWheelDeltaForUI > 0) page--;
        if (Btn(R(608,410,94,36), "Далее") || PlayerInput.ScrollWheelDeltaForUI < 0) page++;
        page = Math.Clamp(page,0,last);
        Label(R(248,410,360,36), $"{page+1} / {last+1}", Dim,.83f,true);
    }

    void DrawMods()
    {
        var mods = ModLoader.Mods.Where(m => m.Name != "ModLoader" && m != Mod).ToArray();
        Pages(mods.Length,7);
        for (int i=0; i<7 && page*7+i<mods.Length; i++)
        {
            Mod entry = mods[page*7+i];
            int y = 60+i*48;
            if (Btn(R(154,y,548,42), $"{entry.DisplayNameClean}   v{entry.Version}"))
            {
                Select(1);
                modOnly = true;
                found = found.Where(id => ItemLoader.GetItem(id)?.Mod == entry).ToList();
                break;
            }
        }
        if (mods.Length == 0) Label(R(154,165,548,40), "Положи .bl в mods и перезапусти BLPC", Dim,.87f,true);
        Label(R(154,450,548,32), "Нажми на мод, чтобы увидеть его предметы", Dim,.76f,true);
    }
}

public sealed class SpawnControl : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (ModContent.GetInstance<MenuSystem>().NoSpawns) maxSpawns = 0;
    }
}
