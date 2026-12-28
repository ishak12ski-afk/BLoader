using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class LauncherForm : Form
{
    private readonly TextBox gamePath;
    private readonly TextBox result;
    private readonly ListBox packages;
    private readonly string modsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mods");

    internal LauncherForm(string game)
    {
        Text = "BLPC • Кроличья нора";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(640, 556);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(27, 24, 39);
        ForeColor = Color.FromArgb(240, 234, 251);
        Font = new Font("Segoe UI", 10);

        var title = new Label
        {
            Text = "Кроличья нора",
            Font = new Font("Segoe UI", 21, FontStyle.Bold),
            ForeColor = Color.FromArgb(219, 184, 255),
            Bounds = new Rectangle(24, 16, 590, 42)
        };
        Controls.Add(title);
        Controls.Add(new Label { Text = "Установка Terraria", Bounds = new Rectangle(24, 73, 590, 24) });
        gamePath = new TextBox { Text = game, Bounds = new Rectangle(24, 99, 490, 28), ReadOnly = true };
        Controls.Add(gamePath);
        AddButton("Выбрать", 522, 96, 94, BrowseGame);
        AddButton("Проверить файлы", 24, 145, 146, CheckGame);
        AddButton("Импорт мода", 179, 145, 151, ImportPackage);
        AddButton("Проверить моды", 339, 145, 151, CheckPackages);
        AddButton("Играть", 499, 145, 117, Play);
        AddButton("Вкл. / выкл. мод", 24, 323, 153, TogglePackage);
        packages = new ListBox { Bounds = new Rectangle(24, 198, 592, 122),
            BackColor = Color.FromArgb(39, 32, 52), ForeColor = ForeColor };
        packages.SelectedIndexChanged += delegate
        {
            string file = packages.SelectedItem as string;
            if (file != null)
                ShowResult(() => DescribePackage(file));
        };
        Controls.Add(packages);
        result = new TextBox
        {
            Text = "Выбери пакет для просмотра. «Проверить моды» загружает пакеты без запуска Terraria.",
            Bounds = new Rectangle(24, 370, 592, 158), Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Both, WordWrap = false,
            BackColor = Color.FromArgb(39, 32, 52), ForeColor = ForeColor
        };
        Controls.Add(result);
        RefreshPackages();
    }

    private string DescribePackage(string file)
    {
        BunnyPackage manifest = BunnyPackage.Read(Path.Combine(modsPath, file));
        var selection = PackageSelection.Read(AppDomain.CurrentDomain.BaseDirectory);
        return manifest.Describe() + Environment.NewLine +
            (selection.IsEnabled(manifest.uid) ? "Включён" : "Отключён");
    }

    private void TogglePackage(object sender, EventArgs args)
    {
        string file = packages.SelectedItem as string;
        if (file == null)
            return;
        ShowResult(delegate
        {
            BunnyPackage manifest = BunnyPackage.Read(Path.Combine(modsPath, file));
            PackageSelection.Read(AppDomain.CurrentDomain.BaseDirectory).Toggle(manifest.uid);
            return DescribePackage(file);
        });
    }

    private void AddButton(string text, int x, int y, int width, EventHandler action)
    {
        var button = new Button
        {
            Text = text, Bounds = new Rectangle(x, y, width, 34), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(54, 42, 73),
            ForeColor = ForeColor
        };
        button.Click += action;
        Controls.Add(button);
    }

    private void BrowseGame(object sender, EventArgs args)
    {
        using (var dialog = new OpenFileDialog { Filter = "Terraria.exe|Terraria.exe" })
            if (dialog.ShowDialog(this) == DialogResult.OK)
                gamePath.Text = dialog.FileName;
    }

    private void CheckGame(object sender, EventArgs args)
    {
        ShowResult(delegate
        {
            TerrariaInstallation.Check(gamePath.Text);
            return "Точка входа Terraria и заголовки шейдера и заставки прошли проверку.";
        });
    }

    private void ImportPackage(object sender, EventArgs args)
    {
        using (var dialog = new OpenFileDialog { Filter = "Пакеты Bunny Loader|*.bl;*.bmod" })
            if (dialog.ShowDialog(this) == DialogResult.OK)
                ShowResult(delegate
                {
                    if (!ModDirectory.IsPackage(dialog.FileName))
                        throw new InvalidDataException("Нужен файл .bl или .bmod.");
                    BunnyPackage manifest = BunnyPackage.Read(dialog.FileName);
                    Directory.CreateDirectory(modsPath);
                    string file = Path.GetFileName(dialog.FileName);
                    File.Copy(dialog.FileName, Path.Combine(modsPath, file));
                    RefreshPackages();
                    packages.SelectedItem = file;
                    return manifest.Describe();
                });
    }

    private void RefreshPackages()
    {
        packages.Items.Clear();
        if (Directory.Exists(modsPath))
            packages.Items.AddRange(Directory.EnumerateFiles(modsPath).Where(ModDirectory.IsPackage)
                .Select(Path.GetFileName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private void Play(object sender, EventArgs args)
    {
        ShowResult(delegate
        {
            string game = TerrariaInstallation.Check(gamePath.Text);
            Hide();
            try { return "Terraria завершилась с кодом " + GameHost.Run(game) + "."; }
            finally { Show(); }
        });
    }

    private void CheckPackages(object sender, EventArgs args)
    {
        ShowResult(delegate
        {
            RefreshPackages();
            string report;
            ModDirectory.Load(AppDomain.CurrentDomain.BaseDirectory, out report, TerrariaInstallation.Check(gamePath.Text));
            return string.IsNullOrWhiteSpace(report) ? "Папка mods пуста." : report;
        });
    }

    private void ShowResult(Func<string> action)
    {
        try { result.Text = action(); }
        catch (Exception error) { result.Text = error.GetBaseException().Message; }
    }
}
