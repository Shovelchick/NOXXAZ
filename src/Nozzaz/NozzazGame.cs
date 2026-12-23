using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Nozzaz.Audio;
using Nozzaz.Core;
using Nozzaz.Rendering;
using Nozzaz.Screens;
using N = System.Numerics;

namespace Nozzaz;

public enum Screen { Title, ShipSelect, Intro, Playing, Paused, GameOver, Victory }

public sealed class NozzazGame : Game
{
    private const float Step = 1f / 60;
    private const int Width = 1920, Height = 1080;

    private static readonly string Version = typeof(NozzazGame).Assembly.GetName().Version!.ToString(3);
    private readonly GraphicsDeviceManager _graphics;
    private readonly LaunchOptions _options;
    private readonly SaveData _save = SaveData.Load();
    private readonly string _content = Path.Combine(AppContext.BaseDirectory, "Content");
    private StageData[] _stages = [];
    private SpriteBatch _batch = null!;
    private RenderTarget2D _canvas = null!;
    private Assets _assets = null!;
    private AudioBank _audio = null!;
    private Scene _scene = null!;
    private Font _font = null!;
    private Hud _hud = null!;
    private World _world = null!;
    private Screen _screen;
    private float _time, _screenTime, _banner;
    private int _introLine = -1;
    private int _ship;
    private float _flash;
    private KeyboardState _keys, _previousKeys;
    private GamePadState _pad, _previousPad;
    private int _frame;
    private string? _capture;

    public NozzazGame(LaunchOptions options)
    {
        _options = options;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8,
            SynchronizeWithVerticalRetrace = true,
            GraphicsProfile = GraphicsProfile.HiDef,
            IsFullScreen = options.Fullscreen,
            HardwareModeSwitch = false,
        };
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60);
        InactiveSleepTime = TimeSpan.Zero;
        Window.AllowUserResizing = true;
        Window.Title = "NOZZAZ";
        IsMouseVisible = false;
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _canvas = new RenderTarget2D(GraphicsDevice, Width, Height, false, SurfaceFormat.Color,
            DepthFormat.Depth24Stencil8, 4, RenderTargetUsage.DiscardContents);
        _assets = new Assets(GraphicsDevice, _content);
        _audio = new AudioBank(_content);
        _scene = new Scene(GraphicsDevice, _assets);
        _scene.Flat = _save.FlatGraphics || _options.Flat;
        _scene.AimLine = _save.AimLine;
        _ship = _options.CaptureDirectory is null ? Math.Clamp(_save.Ship, 0, ShipSpec.All.Count - 1) : _options.Ship;
        _font = new Font(_assets);
        _hud = new Hud(_assets, _font);
        _stages = [.. Enumerable.Range(1, 5).Select(i => StageData.Load(Path.Combine(_content, "Stages", $"stage{i}.json")))];
        ShowTitle();
    }

    protected override void UnloadContent()
    {
        _scene.Dispose();
        _audio.Dispose();
        _assets.Dispose();
        _canvas.Dispose();
        _batch.Dispose();
    }

    private void Switch(Screen screen)
    {
        _screen = screen;
        _screenTime = 0;
    }

    private void ShowTitle()
    {
        _world = new World(_stages[0], 3, 0);
        _scene.Particles.Clear();
        _flash = 0;
        _audio.Silence();
        _audio.Music("title");
        Switch(Screen.Title);
    }

    private void ShowIntro(int stage, int lives, int score)
    {
        _world = new World(_stages[stage - 1], lives, score, seed: stage, ship: ShipSpec.All[_ship]);
        _scene.Particles.Clear();
        _flash = 0;
        _audio.Silence();
        _audio.Music("intro");
        _introLine = -1;
        Switch(Screen.Intro);
    }

    private void StartStage()
    {
        _audio.Silence();
        _audio.Music($"stage{_world.Stage.Number}");
        _audio.Say("start", "VOSS", "Kestrel on the line. Let's get loud.");
        _banner = 3;
        Switch(Screen.Playing);
    }

    private bool Pressed(Keys key, Buttons? button = null) =>
        _keys.IsKeyDown(key) && !_previousKeys.IsKeyDown(key)
        || button is { } b && _pad.IsButtonDown(b) && !_previousPad.IsButtonDown(b);

    private bool Confirm => Pressed(Keys.Enter, Buttons.Start) || Pressed(Keys.Space, Buttons.A);

    protected override void Update(GameTime gameTime)
    {
        (_previousKeys, _keys) = (_keys, Keyboard.GetState());
        (_previousPad, _pad) = (_pad, GamePad.GetState(PlayerIndex.One));
        _time += Step;
        _screenTime += Step;

        if (Pressed(Keys.F11) || Pressed(Keys.F)) _graphics.ToggleFullScreen();
        if (Pressed(Keys.N)) _audio.Muted = !_audio.Muted;
        if (Pressed(Keys.O, Buttons.LeftShoulder))
        {
            _scene.AimLine = !_scene.AimLine;
            _save.AimLine = _scene.AimLine;
            _save.Save();
            _audio.Play("blip");
        }
        if (Pressed(Keys.G, Buttons.X))
        {
            _scene.Flat = !_scene.Flat;
            _save.FlatGraphics = _scene.Flat;
            _save.Save();
            _audio.Play("blip");
        }
        _audio.Update(Step);

        if (_options.CaptureDirectory is not null)
        {
            DriveCapture();
        }

        switch (_screen)
        {
            case Screen.Title:
                Simulate(Autopilot.Drive(_world), silent: true);
                if (_world.IsOver || _world.IsComplete || _screenTime > 45) ShowTitle();
                if (Pressed(Keys.I, Buttons.Y)) { _save.InvertClimb = !_save.InvertClimb; _save.Save(); _audio.Play("blip"); }
                if (Confirm) { _audio.Play("blip"); Switch(Screen.ShipSelect); }
                else if (Pressed(Keys.Escape, Buttons.Back)) Exit();
                break;

            case Screen.ShipSelect:
                UpdateShipSelect();
                break;

            case Screen.Intro:
                UpdateIntro();
                break;

            case Screen.Playing:
                if (Pressed(Keys.Escape, Buttons.Start) || !IsActive && _options.CaptureDirectory is null)
                {
                    _audio.Pause(true);
                    Switch(Screen.Paused);
                    break;
                }
                _banner -= Step;
                Simulate(_options.CaptureDirectory is null ? ReadInput()
                    : Autopilot.Drive(_world) with { Missile = _frame % 250 == 0, Bomb = _frame == 1100 }, silent: false);
                if (_world.IsOver) Finish(Screen.GameOver);
                else if (_world.IsComplete)
                {
                    if (_world.Stage.Number < 5) ShowIntro(_world.Stage.Number + 1, _world.Lives, _world.Score);
                    else Finish(Screen.Victory);
                }
                break;

            case Screen.Paused:
                if (Pressed(Keys.Escape, Buttons.Start) || Confirm) { _audio.Pause(false); Switch(Screen.Playing); }
                else if (Pressed(Keys.Q, Buttons.Back)) ShowTitle();
                break;

            default:
                _scene.Particles.Update(Step);
                if (_screenTime > 2 && Confirm) ShowTitle();
                break;
        }

        base.Update(gameTime);
    }

    private PlayerInput ReadInput()
    {
        float Axis(Keys a, Keys b, Keys c, Keys d) =>
            (_keys.IsKeyDown(c) || _keys.IsKeyDown(d) ? 1 : 0) - (_keys.IsKeyDown(a) || _keys.IsKeyDown(b) ? 1 : 0);

        var strafe = Axis(Keys.Left, Keys.A, Keys.Right, Keys.D);
        var climb = Axis(Keys.Down, Keys.S, Keys.Up, Keys.W);
        var stick = _pad.ThumbSticks.Left;
        if (stick.LengthSquared() > 0.04f) { strafe = stick.X; climb = stick.Y; }
        if (_pad.DPad.Left == ButtonState.Pressed) strafe = -1;
        if (_pad.DPad.Right == ButtonState.Pressed) strafe = 1;
        if (_pad.DPad.Down == ButtonState.Pressed) climb = -1;
        if (_pad.DPad.Up == ButtonState.Pressed) climb = 1;
        if (_save.InvertClimb) climb = -climb;

        var fire = _keys.IsKeyDown(Keys.Space) || _keys.IsKeyDown(Keys.LeftControl) || _pad.IsButtonDown(Buttons.A)
            || _pad.Triggers.Right > 0.3f;
        return new(strafe, climb, fire, Pressed(Keys.M, Buttons.B), Pressed(Keys.B, Buttons.Y));
    }

    private void UpdateShipSelect()
    {
        var count = ShipSpec.All.Count;
        var choice = _ship;
        if (Pressed(Keys.Left, Buttons.DPadLeft) || Pressed(Keys.A, Buttons.LeftThumbstickLeft)) choice = (choice + count - 1) % count;
        if (Pressed(Keys.Right, Buttons.DPadRight) || Pressed(Keys.D, Buttons.LeftThumbstickRight)) choice = (choice + 1) % count;
        if (Pressed(Keys.D1)) choice = 0;
        if (Pressed(Keys.D2)) choice = 1;
        if (Pressed(Keys.D3)) choice = 2;
        if (choice != _ship) { _ship = choice; _audio.Play("blip"); }

        if (Confirm)
        {
            _save.Ship = _ship;
            _save.Save();
            _audio.Play("blip");
            ShowIntro(_options.Stage, 3, 0);
        }
        else if (Pressed(Keys.Escape, Buttons.Back)) ShowTitle();
    }

    private void UpdateIntro()
    {
        var lines = _world.Stage.Intro;
        var advance = _introLine < 0 ? _screenTime > 1.2f : _audio.Speaking is null && _screenTime > 1;
        if (_screenTime > 0.3f && (Pressed(Keys.Enter, Buttons.Start) || Pressed(Keys.Escape, Buttons.Back))) { StartStage(); return; }
        if (Pressed(Keys.Space, Buttons.A)) { _audio.Silence(); advance = true; }
        if (!advance) return;

        if (++_introLine >= lines.Count) { StartStage(); return; }
        var line = lines[_introLine];
        _audio.Say($"intro{_world.Stage.Number}_{_introLine}", line.Speaker, line.Text, 0);
        _audio.Update(0);
        _screenTime = 0;
    }

    private void Finish(Screen screen)
    {
        if (_world.Score > _save.HighScore)
        {
            _save.HighScore = _world.Score;
            if (_options.CaptureDirectory is null) _save.Save();
        }
        _audio.Silence();
        _audio.Music(screen == Screen.Victory ? "title" : "intro");
        if (screen == Screen.Victory) _audio.Say("victory", "HALE", "All stations, the Choir is silent. Bring our pilot home.", 0);
        else _audio.Say("gameover", "HALE", "Kestrel, respond. Kestrel, do you copy?", 0);
        Switch(screen);
    }

    private void Simulate(PlayerInput input, bool silent)
    {
        var events = _world.Step(Step, input);
        foreach (var gameEvent in events) React(gameEvent, silent);
        _scene.EmitTrails(_world);
        _scene.Particles.Update(Step);
        _scene.Shake = Math.Max(0, _scene.Shake - Step * 1.8f);
        _flash = Math.Max(0, _flash - Step * 2.5f);
    }

    private void React(GameEvent gameEvent, bool silent)
    {
        void Sound(string name, float volume, N.Vector3 at)
        {
            if (!silent) _audio.Play(name, volume, (_world.Player.X - at.X) / 10);
        }

        void Say(string clip, string speaker, string text, float cooldown = 8)
        {
            if (!silent) _audio.Say(clip, speaker, text, cooldown);
        }

        _ = gameEvent switch
        {
            ShotFired shot => Do(() => Sound(shot.Hostile ? "enemyshot" : "shot", shot.Hostile ? 0.45f : 0.35f, shot.At)),
            Explosion boom => Do(() =>
            {
                _scene.Particles.Explode(new(boom.At.X, boom.At.Y, boom.At.Z), boom.Size);
                Sound(boom.Size > 1.5f ? "boom_big" : "boom_small", Math.Min(1, 0.35f + boom.Size * 0.4f), boom.At);
                if (boom.Size > 1.5f) _scene.Shake = 0.7f;
            }),
            PlayerHit hit => Do(() => { Sound("hit", 0.9f, hit.At); _scene.Shake = 0.5f; Say("hit", "VOSS", "I'm hit! Shields are holding, barely!"); }),
            PlayerDied => Do(() => Say("lost", "HALE", "Kestrel is down! Launch the spare, now!", 3)),
            FuelCollected => Do(() => { Sound("fuel", 0.7f, _world.Player); Say("fuel_got", "PIP", "Fuel recovered. Delicious.", 30); }),
            FuelLow => Do(() => { Sound("alarm", 0.7f, _world.Player); Say("fuel_low", "PIP", "Lieutenant, we are running on fumes. Tag a tank.", 16); }),
            MissileLaunched missile => Do(() => Sound("rocket", 0.8f, missile.At)),
            BombDropped drop => Do(() => Sound("squelch", 0.6f, drop.At)),
            BombDetonated blast => Do(() =>
            {
                _scene.Particles.Explode(new(blast.At.X, blast.At.Y, blast.At.Z), 3);
                Sound("boom_big", 1, blast.At);
                _scene.Shake = 1;
                _flash = 1;
            }),
            RocketLaunched rocket => Do(() => { Sound("rocket", 0.5f, rocket.At); Say("rocket", "RUIZ", "Rockets in the dirt! Eyes up!", 25); }),
            BarrierAhead wall => Do(() =>
            {
                if (wall.Climb) Say("climb", "RUIZ", "Wall coming up! Climb, climb!", 14);
                else Say("low", "RUIZ", "Barrier ahead! Get low and thread it!", 14);
            }),
            BossArrived => Do(() => { if (!silent) { _audio.Music("boss"); _audio.Play("alarm"); } Say("boss", "HALE", "Massive contact, dead ahead. Weapons free."); }),
            BossDestroyed => Do(() => Say("boss_down", "RUIZ", "Oh, that's a kill! Big one's burning!")),
            StageCleared => Do(() => Say("clear", "HALE", "Sector clear. Outstanding flying, Kestrel.")),
        };

        static bool Do(Action action) { action(); return true; }
    }

    // ------------------------------------------------------------ drawing

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_canvas);
        if (_screen == Screen.Intro) DrawIntro();
        else if (_screen == Screen.ShipSelect) DrawShipSelect();
        else
        {
            _scene.Draw(_world, _time);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            DrawOverlay();
            _batch.End();
        }

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        var pp = GraphicsDevice.PresentationParameters;
        var scale = Math.Min(pp.BackBufferWidth / (float)Width, pp.BackBufferHeight / (float)Height);
        var size = new Point((int)(Width * scale), (int)(Height * scale));
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
        _batch.Draw(_canvas, new Rectangle((pp.BackBufferWidth - size.X) / 2, (pp.BackBufferHeight - size.Y) / 2, size.X, size.Y), Color.White);
        _batch.End();

        if (_capture is not null)
        {
            using var stream = File.Create(_capture);
            _canvas.SaveAsPng(stream, Width, Height);
            _capture = null;
        }
        base.Draw(gameTime);
    }

    private void DrawOverlay()
    {
        var cyan = new Color(120, 230, 255);
        var subtitle = _audio.Speaking;
        switch (_screen)
        {
            case Screen.Title:
                _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * 0.35f);
                _font.Draw(_batch, "NOZZAZ", new(960, 180), 210, cyan, 0.5f);
                if (_time % 1f < 0.65f) _font.Draw(_batch, "PRESS ENTER", new(960, 700), 44, Color.White, 0.5f);
                _font.Draw(_batch, $"HIGH SCORE {_save.HighScore:D7}", new(960, 800), 30, new Color(255, 190, 60), 0.5f);
                _font.Draw(_batch, "ARROWS / WASD fly   SPACE fire   M missile   B bomb   O aim line   ESC pause", new(960, 950), 24, cyan, 0.5f);
                _font.Draw(_batch, $"I invert climb: {(_save.InvertClimb ? "ON" : "OFF")}    G graphics: {(_scene.Flat ? "FLAT" : "TEXTURED")}    F fullscreen    N mute", new(960, 995), 24, cyan, 0.5f);
                _font.Draw(_batch, $"v{Version}", new(1890, 1035), 22, Color.Gray, 1);
                return;
            case Screen.GameOver:
            case Screen.Victory:
                _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * Math.Min(0.7f, _screenTime));
                _font.Draw(_batch, _screen == Screen.Victory ? "THE CHOIR IS SILENT" : "GAME OVER", new(960, 380), 90,
                    _screen == Screen.Victory ? cyan : new Color(255, 80, 100), 0.5f);
                _font.Draw(_batch, $"SCORE {_world.Score:D7}", new(960, 540), 50, Color.White, 0.5f);
                if (_screenTime > 2) _font.Draw(_batch, "PRESS ENTER", new(960, 700), 34, Color.White, 0.5f);
                break;
            default:
                if (_flash > 0) _hud.Fill(_batch, 0, 0, Width, Height, Color.White * (_flash * 0.6f));
                _hud.Draw(_batch, _world, _save.HighScore, _time);
                if (_banner > 0 && _screen == Screen.Playing)
                    _font.Draw(_batch, _world.Stage.Title, new(960, 250), 80, Color.White * Math.Min(1, _banner), 0.5f);
                if (_screen == Screen.Paused)
                {
                    _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * 0.6f);
                    _font.Draw(_batch, "PAUSED", new(960, 420), 90, cyan, 0.5f);
                    _font.Draw(_batch, "ESC resume    Q quit to title", new(960, 580), 30, Color.White, 0.5f);
                }
                break;
        }

        if (subtitle is { } line && _screen != Screen.Paused)
            _font.Draw(_batch, $"{line.Speaker}: {line.Text}", new(960, 910), 28, new Color(190, 255, 200), 0.5f);
    }

    private void DrawShipSelect()
    {
        var cyan = new Color(120, 230, 255);
        _scene.DrawShowcase(ShipSpec.All, _ship, _time);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        _font.Draw(_batch, "CHOOSE YOUR SHIP", new(960, 70), 60, cyan, 0.5f);
        for (var i = 0; i < ShipSpec.All.Count; i++)
        {
            var ship = ShipSpec.All[i];
            var x = 360 + i * 600;
            var chosen = i == _ship;
            var color = chosen ? Color.White : Color.Gray;
            if (chosen) _hud.Fill(_batch, x - 250, 590, 500, 6, cyan);
            _font.Draw(_batch, ship.Name, new(x, 620), 46, chosen ? cyan : Color.Gray, 0.5f);
            string[] stats =
            [
                $"SHIELDS  {ship.Shields}",
                $"MAX FUEL  {ship.MaxFuel:0}%",
                $"HANDLING  {(ship.Handling > 1 ? "AGILE" : ship.Handling < 1 ? "HEAVY" : "STANDARD")}",
                $"MISSILE  {ship.MissileCooldown:0}s",
                $"BOMB  {ship.BombCooldown:0}s",
            ];
            for (var row = 0; row < stats.Length; row++)
                _font.Draw(_batch, stats[row], new(x, 700 + row * 48), 28, color, 0.5f);
        }
        _font.Draw(_batch, "LEFT / RIGHT choose    ENTER launch    ESC back", new(960, 1000), 26, cyan, 0.5f);
        _batch.End();
    }

    /// <summary>Stage introduction: letterboxed key art with a slow push-in and voiced captions.</summary>
    private void DrawIntro()
    {
        var theme = Theme.For(_world.Stage.Theme);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

        var index = Math.Max(0, _introLine);
        var art = _assets.Find($"Intro/stage{_world.Stage.Number}_{index}.png");
        // The panels are 7:4, so they fill the screen and the captions sit on translucent bands.
        var view = new Rectangle(0, 0, Width, Height);
        if (art is not null)
        {
            var zoom = 1 + Math.Min(0.06f, _screenTime * 0.01f);
            var scale = Math.Max(view.Width / (float)art.Width, view.Height / (float)art.Height) * zoom;
            _batch.Draw(art, view.Center.ToVector2(), null, Color.White, 0, new(art.Width / 2f, art.Height / 2f), scale, SpriteEffects.None, 0);
        }
        else
        {
            _hud.Fill(_batch, view.X, view.Y, view.Width, view.Height, theme.Haze * 0.6f);
            // Streaking speed lines.
            for (var i = 0; i < 70; i++)
            {
                var y = view.Y + i * 97 % view.Height;
                var x = Width - (_time * (500 + i * 53 % 900) + i * 211) % (Width + 500);
                _hud.Fill(_batch, x, y, 80 + i * 31 % 260, 2 + i % 3, theme.Trim * 0.35f);
            }
        }

        _hud.Fill(_batch, 0, 0, Width, 100, Color.Black * 0.55f);
        _hud.Fill(_batch, 0, 820, Width, Height - 820, Color.Black * 0.65f);
        _font.Draw(_batch, $"STAGE {_world.Stage.Number}", new(64, 36), 34, theme.Trim);
        _font.Draw(_batch, _world.Stage.Title, new(1856, 36), 40, Color.White, 1);

        if (_introLine >= 0 && _introLine < _world.Stage.Intro.Count)
        {
            var line = _world.Stage.Intro[_introLine];
            var shown = line.Text[..Math.Min(line.Text.Length, (int)(_screenTime * 40))];
            _font.Draw(_batch, line.Speaker, new(960, 840), 30, theme.Trim, 0.5f);
            _font.Wrapped(_batch, shown, new(960, 892), 36, Color.White, 1600);
        }
        _font.Draw(_batch, "SPACE next    ENTER skip", new(1856, 1030), 20, Color.Gray, 1);
        _batch.End();
    }

    // ------------------------------------------------------------ unattended capture

    private void DriveCapture()
    {
        Directory.CreateDirectory(_options.CaptureDirectory!);
        _frame++;
        string Shot(string name) => Path.Combine(_options.CaptureDirectory!, name + ".png");

        switch (_frame)
        {
            case 200: _capture = Shot("1-title"); break;
            case 240: Switch(Screen.ShipSelect); break;
            case 320: _capture = Shot("1b-ships"); break;
            case 360: _scene.AimLine = true; ShowIntro(_options.Stage, 3, 0); break;
            case 420: _capture = Shot("2-intro"); break;
            case 430: StartStage(); break;
            case 830: _capture = Shot("3-early"); break;
            case 1012: _capture = Shot("3b-missile"); break;
            case 1148: _capture = Shot("3c-bomb"); break;
            case 1500: _capture = Shot("4-mid"); break;
            case 2300: _capture = Shot("5-later"); break;
        }
        if (_frame > 430 && _world.Boss is { Age: > 3 and < 3.01f + Step }) _capture = Shot("6-boss");
        if (_frame >= 6000 || _world.Boss is { Age: > 4 }) Exit();
    }
}
