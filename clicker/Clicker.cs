using System.Diagnostics;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using SoulMate;
using SoulMate.Graphics;
using SoulMate.Graphics.Resources.Global;
using SoulMate.Logging;
using SoulMate.Mathematics;
using SoulMate.Modules;
using SoulMate.Modules.Audio;

namespace ClickerGame;

/// <summary>
/// Demo clicker game.
///  - Big button in the middle: +ClickPower points and a click sound.
///  - Blue button (bottom left):  upgrade, increases ClickPower by 1.
///  - Orange button (bottom right): auto clicker. 5 purchases total (see the constants below).
///    The 5 pips above it show the auto clicker level.
/// There is no text renderer yet, so all numbers are shown in the window title.
/// </summary>
public sealed class Clicker : GameLogic
{
	// ---------------- Tuning ----------------
	// Upgrade: cost of level n = BaseUpgradeCost * UpgradeCostGrowth^n   (10, 15, 22, 34, 51, ...)
	private const long BaseUpgradeCost = 10;
	private const double UpgradeCostGrowth = 1.5;
	private const int PointsPerUpgrade = 1;

	// Auto clicker: first purchase 500, every next purchase costs double (500, 1000, 2000, 4000, 8000).
	// Level 1 clicks every 5s, every level is 1s faster, level 5 clicks every 1s and is the max.
	private const long AutoBaseCost = 500;
	private const int AutoMaxLevel = 5;
	private const float AutoStartInterval = 5F;
	private const float AutoIntervalStep = 1F;

	// ---------------- Layout (designed for 800x600, scaled to the framebuffer) ----------------
	private const float DesignWidth = 800F;
	// Frame sizes are read from the images (sheet width / frame count), so any art size works.
	// Each button is drawn with this width in design pixels (height keeps the art's aspect ratio).
	private const float BigWidth = 220F;
	private const float WideWidth = 200F;
	private const float PipWidth = 20F;
	private const int BigFrames = 2;   // normal, pressed
	private const int WideFrames = 4;  // normal, pressed, can't afford, maxed
	private const int PipFrames = 2;   // off, on

	// ---------------- Resources ----------------
	private AudioEngine engine = null!;
	private AudioBuffer clickBuffer = null!;

	private Button clickButton = null!;
	private Button upgradeButton = null!;
	private Button autoButton = null!;
	private readonly Sprite[] pips = new Sprite[AutoMaxLevel];

	// ---------------- State ----------------
	private readonly Stopwatch frameTimer = new();
	private long points;
	private int upgradeLevel;
	private int autoLevel;
	private float autoTimer;
	private float autoFlash; // keeps the big button "pressed" for a moment when the auto clicker fires
	private string lastTitle = "";

	private long ClickPower => 1 + upgradeLevel * PointsPerUpgrade;
	private long UpgradeCost => (long)Math.Round(BaseUpgradeCost * Math.Pow(UpgradeCostGrowth, upgradeLevel));
	private bool AutoMaxed => autoLevel >= AutoMaxLevel;
	private long AutoCost => AutoBaseCost << autoLevel;
	private float AutoInterval => AutoStartInterval - (autoLevel - 1) * AutoIntervalStep; // only valid when autoLevel > 0

	public override void Start()
	{
		var wnd = WindowManager.GameWindow!;
		wnd.Center();
		GraphicsEnvironment.GetAPI().EnableCapability(EnableCap.Blend);
		GraphicsEnvironment.GetAPI().BlendFunc();

		var basePath = Path.Combine(AppContext.BaseDirectory, "resources");

		using (var log = new ScopedLog("init audio engine"))
		{
			engine = AudioModule.Instance.CreateEngine();
			engine.Volume = 0.3F;
		}

		using (var log = new ScopedLog("load sfx"))
		{
			clickBuffer = engine.LoadFileToBuffer(Path.Combine(basePath, "click.wav"));
		}

		// Sprites are positioned in framebuffer pixels (that's what Sprite.Draw projects with),
		// so on HiDPI screens everything is scaled up to keep the same look.
		var fb = wnd.FramebufferSize;
		float s = fb.X / DesignWidth;
		float cx = fb.X / 2F;

		using (var log = new ScopedLog("load sprites"))
		{
			var clickTex = Texture2D.FromFile(Path.Combine(basePath, "button_click.png"));
			var upgradeTex = Texture2D.FromFile(Path.Combine(basePath, "button_upgrade.png"));
			var autoTex = Texture2D.FromFile(Path.Combine(basePath, "button_auto.png"));
			var pipTex = Texture2D.FromFile(Path.Combine(basePath, "pip.png"));

			clickButton = new Button(clickTex, BigFrames, new Vector2(cx, fb.Y / 2F), BigWidth * s, round: true);
			upgradeButton = new Button(upgradeTex, WideFrames, new Vector2(cx - 160 * s, fb.Y - 100 * s), WideWidth * s);
			autoButton = new Button(autoTex, WideFrames, new Vector2(cx + 160 * s, fb.Y - 100 * s), WideWidth * s);

			float pipSpacing = 26 * s;
			float pipStartX = autoButton.Sprite.Position.X - pipSpacing * (AutoMaxLevel - 1) / 2F;
			float pipY = autoButton.Sprite.Position.Y - 55 * s;
			for (int i = 0; i < AutoMaxLevel; i++)
			{
				pips[i] = new Sprite(pipTex)
				{
					Position = new Vector2(pipStartX + i * pipSpacing, pipY),
					Size = FitWidth(pipTex, PipFrames, PipWidth * s)
				};
				SetSheetFrame(pips[i], PipFrames, 0);
			}
		}

		// Background goes in FIRST so everything else is drawn on top of it.
		// It is optional and has no hit test, so it can never block a click.
		var bgPath = Path.Combine(basePath, "background.png");
		if (File.Exists(bgPath))
		{
			var bgTex = Texture2D.FromFile(bgPath);
			// "cover" scaling: fills the whole window, keeps the aspect ratio, extra is cropped by the window edge.
			float cover = MathF.Max(fb.X / (float)bgTex.Width, fb.Y / (float)bgTex.Height);
			var background = new Sprite(bgTex)
			{
				Position = new Vector2(fb.X / 2F, fb.Y / 2F),
				Size = new Vector2(bgTex.Width * cover, bgTex.Height * cover)
			};
			background.SetFrame(0, 0, bgTex.Width, bgTex.Height);
			RendererModule.Drawables.Add(background);
		}
		else
		{
			Logger.Warning("resources/background.png not found, running without background");
		}

		RendererModule.Drawables.Add(clickButton.Sprite);
		RendererModule.Drawables.Add(upgradeButton.Sprite);
		RendererModule.Drawables.Add(autoButton.Sprite);
		foreach (var pip in pips)
		{
			RendererModule.Drawables.Add(pip);
		}

		frameTimer.Restart();
	}

	public override void Terminate()
	{
		clickBuffer.Dispose();
		engine.Dispose();
	}

	public override void Update()
	{
		engine.DrainOneShotQueue();

		var dt = (float)frameTimer.Elapsed.TotalSeconds;
		frameTimer.Restart();

		var input = InputModule.Instance;
		var wnd = WindowManager.GameWindow!;

		// Mouse is in window pixels, sprites are in framebuffer pixels (differs on HiDPI screens).
		var mouse = input.MousePosition;
		float mx = mouse.X * wnd.FramebufferSize.X / wnd.Size.X;
		float my = mouse.Y * wnd.FramebufferSize.Y / wnd.Size.Y;


		bool held = input.IsMouseButtonPressed(MouseButton.Left);
		bool pressedNow = input.WasMouseButtonPressedThisFrame(MouseButton.Left);

		bool overClick = clickButton.Contains(mx, my);
		bool overUpgrade = upgradeButton.Contains(mx, my);
		bool overAuto = autoButton.Contains(mx, my);

		// ---- clicks ----
		if (pressedNow)
		{
			if (overClick)
			{
				Gain();
				PlayClick(1F);
			}
			else if (overUpgrade && points >= UpgradeCost)
			{
				points -= UpgradeCost;
				upgradeLevel++;
				PlayClick(1.5F);
			}
			else if (overAuto && !AutoMaxed && points >= AutoCost)
			{
				points -= AutoCost;
				autoLevel++;
				autoTimer = 0F; // restart the countdown with the new interval
				PlayClick(1.5F);
			}
		}

		// ---- auto clicker ----
		autoFlash = MathF.Max(autoFlash - dt, 0F);
		if (autoLevel > 0)
		{
			autoTimer += dt;
			if (autoTimer >= AutoInterval)
			{
				autoTimer %= AutoInterval; // keeps leftover time, and never fires twice in one frame after a lag spike
				Gain();
				PlayClick(0.8F);
				autoFlash = 0.08F;
			}
		}

		// ---- visuals (frames: 0 normal, 1 pressed, 2 can't afford, 3 maxed) ----
		clickButton.SetFrame((overClick && held) || autoFlash > 0F ? 1 : 0);
		upgradeButton.SetFrame(points < UpgradeCost ? 2 : (overUpgrade && held ? 1 : 0));
		autoButton.SetFrame(AutoMaxed ? 3 : points < AutoCost ? 2 : (overAuto && held ? 1 : 0));
		for (int i = 0; i < pips.Length; i++)
		{
			SetSheetFrame(pips[i], PipFrames, i < autoLevel ? 1 : 0);
		}

		UpdateTitle(wnd);
	}

	// Size that has the given width and keeps the aspect ratio of one frame of the sheet.
	private static Vector2 FitWidth(Texture2D tex, int frames, float width)
	{
		float frameW = tex.Width / frames;
		return new Vector2(width, width * tex.Height / frameW);
	}

	// Selects frame `index` of a horizontal sprite sheet that has `frames` equally wide frames.
	private static void SetSheetFrame(Sprite sprite, int frames, int index)
	{
		int w = sprite.Texture.Width / frames;
		sprite.SetFrame(index * w, 0, w, sprite.Texture.Height);
	}

	private void Gain() => points += ClickPower;

	private void PlayClick(float pitch)
	{
		engine.PlayOneShot(clickBuffer, new AudioOneShotSettings { Pitch = pitch });
	}

	// HUD lives in the window title. (Beocuse there is no text renderer yet in time of creation of this demo)
	private void UpdateTitle(IWindow wnd)
	{
		string auto = AutoMaxed
			? $"Auto: MAX (every {AutoInterval:0}s)"
			: autoLevel == 0
				? $"Auto: {AutoCost} pts (every {AutoStartInterval:0}s)"
				: $"Auto: lvl {autoLevel} (every {AutoInterval:0}s), next {AutoCost} pts";

		string title = $"Points: {points} | +{ClickPower}/click | Upgrade: {UpgradeCost} pts | {auto}";

		// Only touch the window when the text really changed.
		if (title != lastTitle)
		{
			wnd.Title = title;
			lastTitle = title;
		}
	}

	/// <summary>A sprite with a multi-frame horizontal sheet and a hit test.</summary>
	private sealed class Button
	{
		public readonly Sprite Sprite;
		private readonly int frames;
		private readonly bool round;

		public Button(Texture2D texture, int frames, Vector2 position, float width, bool round = false)
		{
			this.frames = frames;
			this.round = round;
			Sprite = new Sprite(texture)
			{
				Position = position,
				Size = FitWidth(texture, frames, width)
			};
			SetFrame(0);
		}

		public void SetFrame(int index) => SetSheetFrame(Sprite, frames, index);

		// Sprite.Position is the CENTER of the sprite.
		public bool Contains(float x, float y)
		{
			float dx = x - Sprite.Position.X;
			float dy = y - Sprite.Position.Y;

			if (round)
			{
				float r = Sprite.Size.X * 0.5F; // circle = inscribed in the frame
				return dx * dx + dy * dy <= r * r;
			}

			return MathF.Abs(dx) <= Sprite.Size.X / 2F && MathF.Abs(dy) <= Sprite.Size.Y / 2F;
		}
	}
}