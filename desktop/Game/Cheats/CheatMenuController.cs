using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class CheatMenuController : IDisposable
{
    private readonly Assembly game;
    private readonly Timer timer;
    private readonly uint processId;
    private readonly System.Collections.Generic.Queue<Action> pending = new System.Collections.Generic.Queue<Action>();
    private CheatActions actions;
    private PlayerPowers powers;
    private GameUpdateComponent component;
    private FieldInfo gameInstance;
    private Form menu;
    private bool pressed;
    private readonly Action<bool> updateMods;

    internal CheatMenuController(Assembly game, Action<bool> updateMods)
    {
        this.game = game;
        this.updateMods = updateMods;
        using (Process current = Process.GetCurrentProcess())
            processId = (uint)current.Id;
        timer = new Timer { Interval = 45 };
        timer.Tick += Attach;
        timer.Start();
    }

    private void Attach(object sender, EventArgs args)
    {
        try
        {
            if (gameInstance == null)
                gameInstance = game.GetType("Terraria.Main", true).GetField("instance",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (gameInstance == null)
                throw new MissingFieldException("Terraria.Main", "instance");
            object instance = gameInstance.GetValue(null);
            if (instance == null)
                return;
            actions = new CheatActions(game);
            powers = new PlayerPowers(actions);
            component = new GameUpdateComponent(instance, Update);
            timer.Stop();
            BootTrace.Step(System.IO.Path.GetDirectoryName(typeof(CheatMenuController).Assembly.Location),
                "Подключён цикл обновления XNA.");
        }
        catch (Exception error)
        {
            timer.Stop();
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(
                    System.IO.Path.GetDirectoryName(typeof(CheatMenuController).Assembly.Location), "blpc-menu.log"),
                    error.GetBaseException().Message + Environment.NewLine);
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private void Update()
    {
        updateMods(actions.Available);
        while (pending.Count != 0)
            pending.Dequeue()();
        if (powers != null)
        {
            try { powers.Tick(); }
            catch (Exception error)
            {
                powers.DisableAll();
                var form = menu as ModMenuForm;
                if (form != null)
                    form.ReportError(error.GetBaseException().Message);
            }
        }

        bool down = GetAsyncKeyState((int)Keys.F8) < 0;
        bool opening = down && !pressed;
        pressed = down;
        if (!opening)
            return;

        IntPtr foreground = GetForegroundWindow();
        uint owner;
        GetWindowThreadProcessId(foreground, out owner);
        if (owner != processId)
            return;
        if (menu != null && menu.Visible)
        {
            menu.Hide();
            return;
        }

        try
        {
            if (!actions.Available)
                return;
            if (menu == null)
                menu = new ModMenuForm(actions, powers, pending.Enqueue);
            menu.Show(new WindowOwner(foreground));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.GetBaseException().Message, "BLPC");
        }
    }

    public void Dispose()
    {
        timer.Dispose();
        if (component != null)
            component.Dispose();
        if (powers != null)
            powers.Dispose();
        if (menu != null)
            menu.Dispose();
    }

    private sealed class WindowOwner : IWin32Window
    {
        internal WindowOwner(IntPtr handle) { Handle = handle; }
        public IntPtr Handle { get; private set; }
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
}
