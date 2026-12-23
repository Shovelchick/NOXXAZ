using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Nozzaz.Audio;
using Nozzaz.Core;
using Nozzaz.Rendering;
using Nozzaz.Screens;
using DisplayMode = Nozzaz.Rendering.DisplayMode;
using N = System.Numerics;

namespace Nozzaz;

public enum Screen { Title, ShipSelect, Intro, Playing, Paused, Options, GameOver, Victory }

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
    /// <summary>Without multisampling, so that the retro styles keep hard edges.</summary>
    private RenderTarget2D _hardCanvas = null!;
    private Assets _assets = null!;
    private AudioBank _audio = null!;
    private Scene _scene = null!;
    private Font _font = null!;
    private Hud _hud = null!;
    private World _world = null!;
    private OptionsMenu _menu = null!;
    private RetroFilter _retro = null!;
    private DisplayMode _display;
    private Screen _screen, _optionsReturn;
    private float _time, _screenTime, _banner;
    private int _introLine = -1;
    private int _ship;
    private float _flash;
    private KeyboardState _keys, _previousKeys;
    private GamePadState _pad, _previousPad;
    /// <summary>Whether the controller was used more recently than the keyboard; prompts follow it.</summary>
    private bool _usingPad;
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
            IsFullScreen = options.Fullscreen || options.CaptureDirectory is null && _save.Fullscreen,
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
        _hardCanvas = new RenderTarget2D(GraphicsDevice, Width, Height, false, SurfaceFormat.Color,
            DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.DiscardContents);
        _assets = new Assets(GraphicsDevice, _content);
        _audio = new AudioBank(_content);
        _scene = new Scene(GraphicsDevice, _assets);
        _font = new Font(_assets);
        _hud = new Hud(_assets, _font);
        _retro = new RetroFilter(GraphicsDevice);
        ShowAs(_options.Flat ? DisplayMode.Procedural
            : _save.Display is { } saved && Enum.IsDefined(saved) ? saved
            : _save.FlatGraphics ? DisplayMode.Procedural : DisplayMode.Fancy);
        _scene.AimLine = _save.AimLine;
        ApplySettings();
        _ship = _options.CaptureDirectory is null ? Math.Clamp(_save.Ship, 0, ShipSpec.All.Count - 1) : _options.Ship;
        _menu = new OptionsMenu(_save, BuildOptions());
        _stages = [.. Enumerable.Range(1, 5).Select(i => StageData.Load(Path.Combine(_content, "Stages", $"stage{i}.json")))];
        _usingPad = GamePad.GetState(PlayerIndex.One).IsConnected;
        ShowTitle();
    }

    protected override void UnloadContent()
    {
        _retro.Dispose();
        _scene.Dispose();
        _audio.Dispose();
        _assets.Dispose();
        _canvas.Dispose();
        _hardCanvas.Dispose();
        _batch.Dispose();
    }

    private void ApplySettings()
    {
        _audio.MusicVolume = _save.MusicVolume / 10f;
        _audio.EffectsVolume = _save.EffectsVolume / 10f;
        _audio.VoiceVolume = _save.VoiceVolume / 10f;
        _scene.ShakeEnabled = _save.ScreenShake;
    }

    private static RetroStyle? StyleOf(DisplayMode mode) => mode switch
    {
        DisplayMode.Cga => RetroStyle.Cga,
        DisplayMode.Ega => RetroStyle.Ega,
        DisplayMode.Vga => RetroStyle.Vga,
        _ => null,
    };

    /// <summary>Procedural draws flat colours and Fancy photo textures; the others have styles of their own.</summary>
    private void ShowAs(DisplayMode mode)
    {
        _display = mode;
        _scene.Style = _hud.Style = _font.Style = StyleOf(mode);
        _scene.Flat = mode == DisplayMode.Procedural;
    }

    private void KeepDisplay(DisplayMode mode)
    {
        ShowAs(mode);
        _save.Display = mode;
        _save.Save();
    }

    private void CycleDisplay(int step)
    {
        var count = Enum.GetValues<DisplayMode>().Length;
        KeepDisplay((DisplayMode)(((int)_display + step + count) % count));
    }

    private static string Name(DisplayMode mode) => mode switch
    {
        DisplayMode.Cga => "CGA  4 COLOURS",
        DisplayMode.Ega => "EGA  16 COLOURS",
        DisplayMode.Vga => "VGA  256 COLOURS",
        _ => mode.ToString().ToUpperInvariant(),
    };

    private void ToggleFullscreen()
    {
        _graphics.ToggleFullScreen();
        _save.Fullscreen = _graphics.IsFullScreen;
        _save.Save();
    }

    private OptionsMenu.Item[] BuildOptions()
    {
        static string OnOff(bool on) => on ? "ON" : "OFF";

        OptionsMenu.Item Volume(string label, Func<int> get, Action<int> set, Action preview) =>
            new(label, () => new string('|', get()).PadRight(10, '.') + $"  {get()}", step =>
            {
                set(Math.Clamp(get() + step, 0, 10));
                ApplySettings();
                preview();
            });

        OptionsMenu.Item Switch(string label, Func<string> value, Action flip) => new(label, value, _ =>
        {
            flip();
            ApplySettings();
            _audio.Play("blip");
        });

        return
        [
            Volume("MUSIC VOLUME", () => _save.MusicVolume, v => _save.MusicVolume = v, () => { }),
            Volume("EFFECTS VOLUME", () => _save.EffectsVolume, v => _save.EffectsVolume = v, () => _audio.Play("blip")),
            Volume("VOICE VOLUME", () => _save.VoiceVolume, v => _save.VoiceVolume = v, _audio.SampleVoice),
            Switch("FULLSCREEN", () => OnOff(_graphics.IsFullScreen), ToggleFullscreen),
            new("DISPLAY", () => Name(_display), step =>
            {
                CycleDisplay(step);
                _audio.Play("blip");
            }),
            Switch("SCREEN SHAKE", () => OnOff(_save.ScreenShake), () => _save.ScreenShake = !_save.ScreenShake),
            Switch("RADIO CAPTIONS IN FLIGHT", () => OnOff(_save.Captions), () => _save.Captions = !_save.Captions),
            Switch("AIM LINE", () => OnOff(_scene.AimLine), () => _save.AimLine = _scene.AimLine = !_scene.AimLine),
            Switch("INVERT CLIMB", () => OnOff(_save.InvertClimb), () => _save.InvertClimb = !_save.InvertClimb),
        ];
    }

    private void OpenOptions()
    {
        _optionsReturn = _screen;
        _menu.Open();
        if (_optionsReturn == Screen.Paused) _audio.PauseMusic(false);
        _audio.Play("blip");
        Switch(Screen.Options);
    }

    private void CloseOptions()
    {
        _save.Save();
        if (_optionsReturn == Screen.Paused) _audio.PauseMusic(true);
        _audio.Play("blip");
        // Coming back to the title keeps the demo flight that was running behind the menu.
        Switch(_optionsReturn);
    }

    private void UpdateOptions()
    {
        if (_optionsReturn == Screen.Title)
        {
            Simulate(Autopilot.Drive(_world), silent: true);
            if (_world.IsOver || _world.IsComplete)
            {
                _world = new World(_stages[0], 3, 0);
                _scene.Particles.Clear();
            }
        }

        var up = Pressed(Keys.Up, Buttons.DPadUp) || Pressed(Keys.W, Buttons.LeftThumbstickUp);
        var down = Pressed(Keys.Down, Buttons.DPadDown) || Pressed(Keys.S, Buttons.LeftThumbstickDown);
        var left = Pressed(Keys.Left, Buttons.DPadLeft) || Pressed(Keys.A, Buttons.LeftThumbstickLeft);
        var right = Pressed(Keys.Right, Buttons.DPadRight) || Pressed(Keys.D, Buttons.LeftThumbstickRight);

        if (Pressed(Keys.Escape, Buttons.Back) || Pressed(Keys.Tab, Buttons.B) || Pressed(Keys.Back, Buttons.Start)) { CloseOptions(); return; }
        if (up) { _menu.Move(-1); _audio.Play("blip"); }
        if (down) { _menu.Move(1); _audio.Play("blip"); }
        if (_menu.OnBack)
        {
            if (Confirm) CloseOptions();
        }
        else if (left) _menu.Change(-1);
        else if (right || Confirm) _menu.Change(1);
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
        _audio.Call("start");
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
        var wasUsingPad = _usingPad;
        NoteDevice();

        if (Pressed(Keys.F11) || Pressed(Keys.F, Buttons.LeftStick)) ToggleFullscreen();
        if (Pressed(Keys.N, Buttons.RightStick)) _audio.Muted = !_audio.Muted;
        if (Pressed(Keys.O, Buttons.LeftShoulder))
        {
            _scene.AimLine = !_scene.AimLine;
            _save.AimLine = _scene.AimLine;
            _save.Save();
            _audio.Play("blip");
        }
        if (Pressed(Keys.G, Buttons.X))
        {
            CycleDisplay(1);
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
                else if (Pressed(Keys.Tab, Buttons.RightShoulder)) OpenOptions();
                else if (Pressed(Keys.Escape, Buttons.Back)) Exit();
                break;

            case Screen.ShipSelect:
                UpdateShipSelect();
                break;

            case Screen.Intro:
                UpdateIntro();
                break;

            case Screen.Playing:
                var unplugged = _previousPad.IsConnected && !_pad.IsConnected && wasUsingPad;
                if (Pressed(Keys.Escape, Buttons.Start) || unplugged || !IsActive && _options.CaptureDirectory is null)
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
                if (Pressed(Keys.Escape, Buttons.Start) || Pressed(Keys.Back, Buttons.B) || Confirm) { _audio.Pause(false); Switch(Screen.Playing); }
                else if (Pressed(Keys.Tab, Buttons.RightShoulder)) OpenOptions();
                else if (Pressed(Keys.Q, Buttons.Back)) ShowTitle();
                break;

            case Screen.Options:
                UpdateOptions();
                break;

            default:
                _scene.Particles.Update(Step);
                if (_screenTime > 2 && Confirm) ShowTitle();
                break;
        }

        base.Update(gameTime);
    }

    private void NoteDevice()
    {
        if (!_pad.IsConnected)
        {
            _usingPad = false;
            return;
        }

        // Sticks and triggers have to move well past rest, so a drifting one does not steal the prompts.
        var moved = _pad.ThumbSticks.Left.LengthSquared() > 0.25f || _pad.ThumbSticks.Right.LengthSquared() > 0.25f
            || _pad.Triggers.Left > 0.5f || _pad.Triggers.Right > 0.5f;
        if (moved || Enum.GetValues<Buttons>().Any(b => _pad.IsButtonDown(b) && !_previousPad.IsButtonDown(b)))
            _usingPad = true;
        else if (_keys.GetPressedKeyCount() > 0)
            _usingPad = false;
    }

    private string Prompt(string keyboard, string controller) => _usingPad ? controller : keyboard;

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
        else if (Pressed(Keys.Escape, Buttons.Back) || Pressed(Keys.Back, Buttons.B)) ShowTitle();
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
        _audio.Call(screen == Screen.Victory ? "victory" : "gameover", 0);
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

        void Say(string category, float cooldown = 8, bool chatter = false)
        {
            if (!silent) _audio.Call(category, cooldown, chatter);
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
            PlayerHit hit => Do(() =>
            {
                Sound("hit", 0.9f, hit.At);
                _scene.Shake = 0.5f;
                if (_world.Shields == 1) Say("shields_low");
                else Say("hit");
            }),
            PlayerDied => Do(() => Say("lost", 3)),
            FuelCollected => Do(() => { Sound("fuel", 0.7f, _world.Player); Say("fuel_got", 30); }),
            FuelLow => Do(() => { Sound("alarm", 0.7f, _world.Player); Say("fuel_low", 16); }),
            MissileLaunched missile => Do(() => { Sound("rocket", 0.8f, missile.At); Say("missile", 15, chatter: true); }),
            BombDropped drop => Do(() => { Sound("squelch", 0.6f, drop.At); Say("bomb", 15, chatter: true); }),
            BombDetonated blast => Do(() =>
            {
                _scene.Particles.Explode(new(blast.At.X, blast.At.Y, blast.At.Z), 3);
                Sound("boom_big", 1, blast.At);
                _scene.Shake = 1;
                _flash = 1;
            }),
            RocketLaunched rocket => Do(() => { Sound("rocket", 0.5f, rocket.At); Say("rocket", 25); }),
            BarrierAhead wall => Do(() => Say(wall.Climb ? "climb" : "low", 14)),
            BossArrived => Do(() => { if (!silent) { _audio.Music("boss"); _audio.Play("alarm"); } Say("boss"); }),
            BossWounded => Do(() => Say("boss_half")),
            BossDestroyed => Do(() => Say("boss_down")),
            StageCleared => Do(() => Say("clear")),
        };

        static bool Do(Action action) { action(); return true; }
    }

    // ------------------------------------------------------------ drawing

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(Canvas);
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
        Present(new Rectangle((pp.BackBufferWidth - size.X) / 2, (pp.BackBufferHeight - size.Y) / 2, size.X, size.Y));

        if (_capture is not null)
        {
            using var shot = new RenderTarget2D(GraphicsDevice, Width, Height);
            GraphicsDevice.SetRenderTarget(shot);
            Present(new Rectangle(0, 0, Width, Height));
            GraphicsDevice.SetRenderTarget(null);
            using var stream = File.Create(_capture);
            shot.SaveAsPng(stream, Width, Height);
            _capture = null;
        }
        base.Draw(gameTime);
    }

    /// <summary>Whether the style's panels have to be opaque.</summary>
    private bool Solid => _hud.Style is { Translucent: false };

    private RenderTarget2D Canvas => _hud.Style is null ? _canvas : _hardCanvas;

    /// <summary>Draws the finished canvas, in the display mode's colours.</summary>
    private void Present(Rectangle area)
    {
        var sampler = _hud.Style is null ? SamplerState.LinearClamp : SamplerState.PointClamp;
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler, effect: _retro.For(_display));
        _batch.Draw(Canvas, area, Color.White);
        _batch.End();
    }

    private void DrawOverlay()
    {
        var cyan = new Color(120, 230, 255);
        var subtitle = _save.Captions || _screen is not (Screen.Playing or Screen.Paused) ? _audio.Speaking : null;
        if (_screen == Screen.Options)
        {
            if (_optionsReturn == Screen.Paused) _hud.Draw(_batch, _world, _save.HighScore, _time, _usingPad);
            _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * (Solid ? 1 : 0.7f));
            _menu.Draw(_batch, _font, _hud, _usingPad);
            return;
        }

        switch (_screen)
        {
            case Screen.Title:
                // A few solid colours cannot dim, so there the lettering gets black boxes over the demo flight.
                if (!Solid) _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * 0.35f);
                else
                {
                    _hud.Fill(_batch, 660, 680, 600, 220, Color.Black);
                    _hud.Fill(_batch, 300, 930, 1320, 100, Color.Black);
                }
                _font.Draw(_batch, "NOZZAZ", new(960, 180), 210, cyan, 0.5f);
                if (_time % 1f < 0.65f) _font.Draw(_batch, Prompt("PRESS ENTER", "PRESS A"), new(960, 700), 44, Color.White, 0.5f);
                _font.Draw(_batch, $"HIGH SCORE {_save.HighScore:D7}", new(960, 800), 30, new Color(255, 190, 60), 0.5f);
                _font.Draw(_batch, Prompt("TAB  OPTIONS", "RB  OPTIONS"), new(960, 865), 30, Color.White, 0.5f);
                _font.Draw(_batch, Prompt("ARROWS / WASD fly   SPACE fire   M missile   B bomb   O aim line   ESC pause",
                    "STICK / D-PAD fly   A / RT fire   B missile   Y bomb   LB aim line   START pause"), new(960, 950), 24, cyan, 0.5f);
                _font.Draw(_batch, $"{Prompt("I", "Y")} invert climb: {(_save.InvertClimb ? "ON" : "OFF")}    {Prompt("G", "X")} display: {Name(_display)}    "
                    + Prompt("F fullscreen    N mute    ESC quit", "LS fullscreen    RS mute    VIEW quit"), new(960, 995), 24, cyan, 0.5f);
                _font.Draw(_batch, $"v{Version}", new(1890, 1035), 22, Color.Gray, 1);
                return;
            case Screen.GameOver:
            case Screen.Victory:
                if (Solid) _hud.Fill(_batch, 560, 320, 800, 440, Color.Black);
                else _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * Math.Min(0.7f, _screenTime));
                _font.Draw(_batch, _screen == Screen.Victory ? "THE CHOIR IS SILENT" : "GAME OVER", new(960, 380), 90,
                    _screen == Screen.Victory ? cyan : new Color(255, 80, 100), 0.5f);
                _font.Draw(_batch, $"SCORE {_world.Score:D7}", new(960, 540), 50, Color.White, 0.5f);
                if (_screenTime > 2) _font.Draw(_batch, Prompt("PRESS ENTER", "PRESS A"), new(960, 700), 34, Color.White, 0.5f);
                break;
            default:
                if (_flash > (Solid ? 0.6f : 0)) _hud.Fill(_batch, 0, 0, Width, Height, Color.White * (_flash * 0.6f));
                _hud.Draw(_batch, _world, _save.HighScore, _time, _usingPad);
                if (_banner > 0 && _screen == Screen.Playing)
                    _font.Draw(_batch, _world.Stage.Title, new(960, 250), 80, Color.White * Math.Min(1, _banner), 0.5f);
                if (_screen == Screen.Paused)
                {
                    if (Solid) _hud.Fill(_batch, 360, 380, 1200, 270, Color.Black);
                    else _hud.Fill(_batch, 0, 0, Width, Height, Color.Black * 0.6f);
                    _font.Draw(_batch, "PAUSED", new(960, 420), 90, cyan, 0.5f);
                    _font.Draw(_batch, Prompt("ESC resume    TAB options    Q quit to title", "START resume    RB options    VIEW quit to title"), new(960, 580), 30, Color.White, 0.5f);
                }
                break;
        }

        if (subtitle is { } line && _screen != Screen.Paused)
            _hud.Radio(_batch, line.Speaker, line.Text, new(1280, 104), 592, 128, 21, new Color(190, 255, 200));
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
        _font.Draw(_batch, Prompt("LEFT / RIGHT choose    ENTER launch    ESC back", "D-PAD choose    A launch    B back"), new(960, 1000), 26, cyan, 0.5f);
        _batch.End();
    }

    /// <summary>Stage introduction: full-screen key art with a slow push-in, voiced by the radio panel.</summary>
    private void DrawIntro()
    {
        var theme = Theme.For(_world.Stage.Theme);
        GraphicsDevice.Clear(Color.Black);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, _hud.Style is null ? SamplerState.LinearClamp : SamplerState.PointClamp);

        var index = Math.Max(0, _introLine);
        var panel = $"Intro/stage{_world.Stage.Number}_{index}.png";
        var art = _hud.Style is { } style ? _assets.Repainted(panel, style) : _assets.Find(panel);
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

        var titleWidth = MathF.Max(_font.Width(_world.Stage.Title, 40), _font.Width("STAGE 0", 34));
        _hud.Fill(_batch, 40, 24, titleWidth + 48, 124, Color.Black * 0.65f);
        _font.Draw(_batch, $"STAGE {_world.Stage.Number}", new(64, 40), 34, theme.Trim);
        _font.Draw(_batch, _world.Stage.Title, new(64, 90), 40, Color.White);

        if (_introLine >= 0 && _introLine < _world.Stage.Intro.Count)
        {
            var line = _world.Stage.Intro[_introLine];
            var shown = line.Text[..Math.Min(line.Text.Length, (int)(_screenTime * 40))];
            _hud.Radio(_batch, line.Speaker, line.Text, new(1024, 24), 872, 224, 28, theme.Trim, shown.Length);
        }
        _font.Draw(_batch, Prompt("SPACE next    ENTER skip", "A next    START skip"), new(1856, 1030), 20, Color.LightGray, 1);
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
            case 325: ShowTitle(); OpenOptions(); break;
            case 350: _capture = Shot("1c-options"); break;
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
