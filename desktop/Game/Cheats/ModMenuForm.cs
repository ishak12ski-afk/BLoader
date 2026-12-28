// Layout adapted from Bunny Loader's CheatBridge.java.
// Required Notice: Copyright (c) 2026 JonataOliveiraa (https://github.com/JonataOliveiraa/Bunny-Loader)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class ModMenuForm : Form
{
    private static readonly Color PanelBlue = Color.FromArgb(63, 82, 151);
    private static readonly Color WellBlue = Color.FromArgb(44, 58, 107);
    private static readonly Color ButtonBlue = Color.FromArgb(82, 104, 182);
    private static readonly Color Outline = Color.FromArgb(19, 22, 37);
    private static readonly Color Gold = Color.FromArgb(233, 180, 58);

    private readonly CheatActions actions;
    private readonly PlayerPowers powers;
    private readonly Action<Action> enqueue;
    private readonly Panel content;
    private readonly Label status;
    private readonly List<Button> sections = new List<Button>();

    internal ModMenuForm(CheatActions actions, PlayerPowers powers, Action<Action> enqueue)
    {
        this.actions = actions;
        this.powers = powers;
        this.enqueue = enqueue;
        Text = "BLPC • Меню модов";
        ClientSize = new Size(764, 432);
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = PanelBlue;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var sidebar = new Panel { BackColor = WellBlue, Bounds = new Rectangle(0, 0, 116, 432) };
        var rail = new Panel { BackColor = WellBlue, Bounds = new Rectangle(648, 0, 116, 432) };
        content = new Panel { Bounds = new Rectangle(128, 16, 508, 367) };
        status = new Label { Bounds = new Rectangle(136, 390, 494, 32), AutoEllipsis = true, Text = "Одиночная игра • F8" };
        Controls.AddRange(new Control[] { sidebar, rail, content, status });

        AddSection(sidebar, "Силы", ShowPowers);
        AddSection(sidebar, "Предметы", () => ShowCatalog("Предметы", "ItemID", "GetItemNameValue", "Выдать", "Количество", 9999, actions.GiveItem));
        AddSection(sidebar, "NPC", () => ShowCatalog("NPC", "NPCID", "GetNPCNameValue", "Призвать", "Количество", 50, actions.SpawnNpc));
        AddSection(sidebar, "Баффы", () => ShowCatalog("Баффы", "BuffID", "GetBuffName", "Применить", "Минуты", 60, actions.ApplyBuff));
        AddSection(sidebar, "Моды", ShowMods);
        AddButton(rail, "Закрыть", new Rectangle(8, 12, 100, 38), Hide);
        AddLabel(rail, "Время суток", new Rectangle(8, 75, 100, 25));
        AddWorldAction(rail, "Рассвет", 105, true, 0);
        AddWorldAction(rail, "Полдень", 152, true, 27000);
        AddWorldAction(rail, "Закат", 199, false, 0);
        AddWorldAction(rail, "Полночь", 246, false, 16200);

        SelectSection(sections[0], ShowPowers);
        FormClosing += delegate(object sender, FormClosingEventArgs args)
        {
            if (args.CloseReason == CloseReason.UserClosing)
            {
                args.Cancel = true;
                Hide();
            }
        };
    }

    private void AddSection(Panel sidebar, string title, Action show)
    {
        var button = AddButton(sidebar, title, new Rectangle(8, 24 + sections.Count * 55, 100, 44), null);
        button.Click += delegate { SelectSection(button, show); };
        sections.Add(button);
    }

    private void SelectSection(Button selected, Action show)
    {
        foreach (Button button in sections)
            button.FlatAppearance.BorderColor = button == selected ? Gold : Outline;
        while (content.Controls.Count != 0)
            content.Controls[0].Dispose();
        show();
    }

    private void ShowPowers()
    {
        AddLabel(content, "Силы игрока", new Rectangle(4, 3, 500, 32));
        AddButton(content, "Восстановить здоровье", new Rectangle(4, 48, 245, 50),
            () => Queue("Здоровье восстановлено", actions.RestoreHealth));
        AddButton(content, "Восстановить ману", new Rectangle(255, 48, 245, 50),
            () => Queue("Мана восстановлена", actions.RestoreMana));
        AddPower("Бессмертие", PlayerPower.Invincibility, 4, 110);
        AddPower("Быстрое возрождение", PlayerPower.FastRespawn, 255, 110);
        AddPower("Бесконечная мана", PlayerPower.InfiniteMana, 4, 161);
        AddPower("Без урона от падения", PlayerPower.NoFallDamage, 255, 161);
        AddPower("Полное зрение", PlayerPower.FullVision, 4, 212);
        AddButton(content, "Выключить всё", new Rectangle(255, 212, 245, 43),
            () => Queue("Все силы отключены", powers.DisableAll));
    }

    private void AddPower(string title, PlayerPower power, int x, int y)
    {
        Button button = AddButton(content, title, new Rectangle(x, y, 245, 43),
            () => Queue(title, () => powers.Toggle(power)));
        Action paint = () =>
        {
            bool enabled = powers.IsEnabled(power);
            button.Text = enabled ? title + " · вкл." : title;
            button.BackColor = enabled ? Color.FromArgb(34, 168, 81) : ButtonBlue;
        };
        powers.Changed += paint;
        button.Disposed += delegate { powers.Changed -= paint; };
        paint();
    }

    internal void ReportError(string message) { status.Text = message; }

    private void ShowCatalog(string title, string catalog, string names, string verb, string unit,
        int maximum, Action<int, int> apply)
    {
        AddLabel(content, title, new Rectangle(4, 3, 500, 28));
        AddLabel(content, "Поиск по имени или ID", new Rectangle(4, 34, 350, 24));
        var search = new TextBox { Bounds = new Rectangle(4, 62, 500, 27), BackColor = WellBlue, ForeColor = Color.White };
        var results = new ListBox { Bounds = new Rectangle(4, 100, 500, 210), BackColor = WellBlue, ForeColor = Color.White };
        AddLabel(content, unit, new Rectangle(4, 330, 88, 29));
        var quantity = new NumericUpDown { Bounds = new Rectangle(94, 327, 93, 30), Minimum = 1, Maximum = maximum };
        content.Controls.AddRange(new Control[] { search, results, quantity });
        Button submit = AddButton(content, verb, new Rectangle(343, 324, 161, 36), delegate
        {
            var row = results.SelectedItem as CatalogEntry;
            if (row == null)
                return;
            int value = (int)quantity.Value;
            Queue(row.Name, () => apply(row.Id, value));
        });
        submit.Enabled = false;
        results.SelectedIndexChanged += delegate { submit.Enabled = results.SelectedIndex >= 0; };
        List<CatalogEntry> entries;
        try { entries = actions.Catalog(catalog, names); }
        catch (Exception error) { status.Text = error.GetBaseException().Message; return; }
        search.TextChanged += delegate { Filter(results, entries, search.Text); };
        Filter(results, entries, "");
    }

    private static void Filter(ListBox results, List<CatalogEntry> entries, string filter)
    {
        string query = filter.Trim();
        int id;
        bool numeric = int.TryParse(query, out id);
        results.BeginUpdate();
        try
        {
            results.Items.Clear();
            foreach (CatalogEntry entry in entries)
                if (numeric ? entry.Id == id : entry.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    results.Items.Add(entry);
        }
        finally { results.EndUpdate(); }
    }

    private void ShowMods()
    {
        AddLabel(content, "Журнал модов", new Rectangle(4, 3, 500, 32));
        string path = Path.Combine(Path.GetDirectoryName(GetType().Assembly.Location), "mods", "blpc.log");
        string log;
        try { log = File.Exists(path) ? File.ReadAllText(path) : "Журнал пока пуст."; }
        catch (IOException error) { log = error.Message; }
        content.Controls.Add(new TextBox { Bounds = new Rectangle(4, 44, 500, 319), Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, BackColor = WellBlue, ForeColor = Color.White, Text = log });
    }

    private void AddWorldAction(Panel rail, string title, int y, bool day, double ticks)
    {
        AddButton(rail, title, new Rectangle(8, y, 100, 38), () => Queue(title, () => actions.SetTime(day, ticks)));
    }

    private void Queue(string title, Action action)
    {
        enqueue(delegate
        {
            try { action(); status.Text = "Применено: " + title; }
            catch (Exception error) { status.Text = error.GetBaseException().Message; }
        });
    }

    private static void AddLabel(Control parent, string title, Rectangle bounds)
    {
        parent.Controls.Add(new Label { Text = title, Bounds = bounds, ForeColor = Color.White });
    }

    private static Button AddButton(Control parent, string text, Rectangle bounds, Action action)
    {
        var button = new Button { Text = text, Bounds = bounds, FlatStyle = FlatStyle.Flat,
            BackColor = ButtonBlue, ForeColor = Color.White };
        button.FlatAppearance.BorderColor = Outline;
        button.FlatAppearance.BorderSize = 2;
        if (action != null)
            button.Click += delegate { action(); };
        parent.Controls.Add(button);
        return button;
    }
}
