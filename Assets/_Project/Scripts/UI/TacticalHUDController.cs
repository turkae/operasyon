using Joak.Core;
using Joak.Player;
using Joak.Vehicles;
using Joak.Weapons;
using Joak.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Dokunmatik HUD'u kurar ve oyun durumuna göre günceller.</summary>
    public sealed class TacticalHUDController : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform safe, common, foot, drive;
        private Rect appliedSafeArea;

        private SquadRosterUI roster;
        private CompassBarUI compass;
        private TacticalRadarUI radar;
        private WeaponReadoutUI readout;
        private SpeedometerUI speedometer;
        private HUDCustomizer customizer;
        private PauseSettingsUI pause;
        private MissionCompleteUI result;
        private DynamicJoystick joystick;
        private HudButton context, special, skip;
        private Image crosshair, hitMarker, vignette, healthBar, marker;
        private Text prompt, subtitle, markerDistance, specialCount;

        private PlayerController player;
        private TacticalInput input;
        private WeaponSystem weapons;
        private InteractionController interaction;
        private HealthSystem health;

        private float hitTimer, hurt, lastHealth, endTimer;
        private int smoke = 3;
        private float smokeCooldown;

        private void Start()
        {
            BuildCanvas();
            HealthSystem.AnyDamaged += OnDamaged;
            if (RadioDialogueSystem.Instance != null) RadioDialogueSystem.Instance.ExternalSubtitles = true;
        }

        private void OnDestroy() => HealthSystem.AnyDamaged -= OnDamaged;

        private void OnDamaged(HealthSystem target, DamageInfo info)
        {
            if (player != null && info.attacker == player.gameObject && target.team == Team.Hostile) hitTimer = 0.18f;
        }

        // ---------------------------------------------------------------- Kurulum

        private void BuildCanvas()
        {
            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<StandaloneInputModule>();
            }

            var holder = new GameObject("HUD");
            holder.transform.SetParent(transform, false);
            canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(2000f, 900f);
            scaler.matchWidthOrHeight = 1f;
            holder.AddComponent<GraphicRaycaster>();

            RectTransform full = UIKit.Stretch("Overlay", canvas.transform);
            vignette = UIKit.Fill(UIKit.Stretch("Damage", full), Color.clear);
            safe = UIKit.Stretch("SafeArea", canvas.transform);
            foot = UIKit.Stretch("Foot", safe); // tam ekran bakış alanı en altta
            common = UIKit.Stretch("Common", safe);
            drive = UIKit.Stretch("Drive", safe);

            customizer = gameObject.AddComponent<HUDCustomizer>();
            customizer.Build(canvas, safe);
            BuildFoot();
            BuildCommon();

            speedometer = gameObject.AddComponent<SpeedometerUI>();
            speedometer.Build(drive, customizer.Register);
            drive.gameObject.SetActive(false);

            skip = UIKit.TextButton(safe, "Atla  ▶▶", Vector2.right, new Vector2(-50f, 50f), new Vector2(240f, 80f),
                () => MissionDirector.Instance.SkipCinematic());
            pause = gameObject.AddComponent<PauseSettingsUI>();
            pause.Build(safe, customizer);
            result = gameObject.AddComponent<MissionCompleteUI>();
            result.Build(safe);
        }

        private void BuildFoot()
        {
            // Bakış alanı en altta: diğer her şey onun üstünde dokunuş alır.
            RectTransform look = UIKit.Stretch("Look", foot);
            UIKit.Fill(look, Color.clear, true);
            look.gameObject.AddComponent<LookArea>().Dragged += delta => input?.AddLookPixels(delta);

            RectTransform zone = UIKit.Node("JoystickZone", foot, Vector2.zero, Vector2.zero, new Vector2(700f, 520f));
            UIKit.Fill(zone, Color.clear, true);
            joystick = zone.gameObject.AddComponent<DynamicJoystick>();
            joystick.Build(zone);

            RectTransform cluster = UIKit.Node("Cluster", foot, Vector2.right, new Vector2(-30f, 40f), new Vector2(560f, 540f));
            Vector2 corner = Vector2.right;
            HudButton fire = UIKit.RoundButton(cluster, Icon.Fire, corner, new Vector2(-130f, 70f), 200f,
                () => input?.SetFire(true), () => input?.SetFire(false));
            fire.Dragged += delta => input?.AddLookPixels(delta);
            UIKit.RoundButton(cluster, Icon.Scope, corner, new Vector2(-10f, 280f), 120f, AimDown, AimUp);
            UIKit.RoundButton(cluster, Icon.Sprint, corner, new Vector2(-350f, 190f), 108f,
                () => input?.SetSprint(true), () => input?.SetSprint(false));
            UIKit.RoundButton(cluster, Icon.Crouch, corner, new Vector2(-365f, 40f), 108f, () => input?.PressCrouch());
            context = UIKit.RoundButton(cluster, Icon.Reload, corner, new Vector2(-190f, 300f), 122f,
                () => interaction?.PressContext());
            special = UIKit.RoundButton(cluster, Icon.Smoke, corner, new Vector2(-40f, 430f), 108f, Special);
            UIKit.Picture(special.transform, Icon.Arc, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f), UIKit.Amber);
            specialCount = UIKit.Label(special.transform, "3", 24, Vector2.right, new Vector2(6f, -2f), new Vector2(40f, 30f));
            UIKit.RoundButton(cluster, Icon.Swap, corner, new Vector2(-190f, 450f), 92f, () => input?.PressSwitchWeapon());
            UIKit.RoundButton(cluster, Icon.Crosshair, corner, new Vector2(-320f, 340f), 80f, () => input?.PressFireMode());
            customizer.Register(cluster, "foot.cluster");

            RectTransform ammo = UIKit.Node("Ammo", foot, Vector2.right, new Vector2(-30f, 6f), new Vector2(320f, 180f));
            readout = gameObject.AddComponent<WeaponReadoutUI>();
            readout.Build(ammo);
            // Siluet ateş düğmesinin altında kalmasın diye sayaç grubu sola alınır.
            ammo.anchoredPosition = new Vector2(-520f, 6f);
            customizer.Register(ammo, "foot.ammo");

            crosshair = UIKit.Picture(canvas.transform, Icon.Crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f), Color.white);
            hitMarker = UIKit.Picture(canvas.transform, Icon.Crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f), UIKit.Bad);
            hitMarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private void BuildCommon()
        {
            RectTransform card = UIKit.GlassPanel(common, new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(440f, 124f));
            RectTransform list = UIKit.Node("Roster", common, new Vector2(0f, 1f), new Vector2(24f, -150f), new Vector2(330f, 216f));
            roster = gameObject.AddComponent<SquadRosterUI>();
            roster.Build(card, list);
            customizer.Register(card, "mission");
            customizer.Register(list, "roster");

            compass = gameObject.AddComponent<CompassBarUI>();
            compass.Build(common);

            RectTransform top = UIKit.Node("Top", common, Vector2.one, new Vector2(-250f, -20f), new Vector2(90f, 90f));
            UIKit.RoundButton(top, Icon.Pause, Vector2.one, Vector2.zero, 88f, () => GameManager.Instance.Pause());
            radar = gameObject.AddComponent<TacticalRadarUI>();
            radar.Build(common);

            RectTransform bar = UIKit.Node("Health", common, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(360f, 14f));
            UIKit.Fill(bar, UIKit.Glass);
            healthBar = UIKit.Fill(UIKit.Stretch("Value", bar), UIKit.Good);

            prompt = UIKit.Label(common, string.Empty, 32, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(700f, 44f));
            subtitle = UIKit.Label(common, string.Empty, 32, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(1000f, 100f));
            marker = UIKit.Picture(common, Icon.Marker, Vector2.zero, Vector2.zero, new Vector2(34f, 34f), UIKit.Amber);
            marker.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            markerDistance = UIKit.Label(marker.transform, string.Empty, 22, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(160f, 28f));
        }

        // ---------------------------------------------------------------- Düğmeler

        private void AimDown()
        {
            if (input == null) return;
            if (GameManager.Instance.Settings.adsOnHold) input.SetAimHeld(true);
            else input.ToggleAim();
        }

        private void AimUp()
        {
            if (input != null) input.SetAimHeld(false);
        }

        private static bool RadioTime =>
            MissionDirector.Instance != null && MissionDirector.Instance.IsWaitingFor(MissionSignal.RadioCallPressed);

        private void Special()
        {
            if (RadioTime)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.Play2D(Sfx.RadioOpen);
                MissionDirector.Instance.Report(MissionSignal.RadioCallPressed);
                return;
            }

            Camera view = Camera.main;
            if (player == null || view == null || smoke <= 0 || smokeCooldown > 0f) return;
            smoke--;
            smokeCooldown = 1.5f;
            SmokeGrenade.Throw(player.transform.position + Vector3.up * 1.5f + view.transform.forward * 0.6f, view.transform.forward);
        }

        // ---------------------------------------------------------------- Güncelleme

        private void FindPlayer()
        {
            MissionPopulator world = MissionPopulator.Instance;
            if (player != null || world == null || world.Player == null) return;
            player = world.Player;
            input = player.GetComponent<TacticalInput>();
            weapons = player.GetComponent<WeaponSystem>();
            interaction = player.GetComponent<InteractionController>();
            health = player.GetComponent<HealthSystem>();
            input.ExternalControls = Application.isMobilePlatform;
            lastHealth = health.Health;
        }

        private void ApplySafeArea()
        {
            Rect area = Screen.safeArea;
            if (area == appliedSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            appliedSafeArea = area;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        private void Update()
        {
            if (canvas == null) return;
            ApplySafeArea();
            FindPlayer();

            GameState state = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
            pause.Show(state == GameState.Paused && !customizer.Editing);
            if (state == GameState.Completed || state == GameState.Failed)
            {
                endTimer += Time.unscaledDeltaTime;
                if (endTimer > (state == GameState.Completed ? 4f : 2f)) result.Show(state == GameState.Completed);
            }

            MissionDirector director = MissionDirector.Instance;
            MissionPopulator world = MissionPopulator.Instance;
            if (director == null || world == null || player == null) return;

            bool cinematic = director.CanSkipCinematic || state == GameState.Completed || state == GameState.Failed;
            bool driving = world.Lead != null && world.Lead.Occupied;
            common.gameObject.SetActive(!cinematic);
            foot.gameObject.SetActive(!cinematic && !driving);
            drive.gameObject.SetActive(!cinematic && driving);
            skip.gameObject.SetActive(director.CanSkipCinematic && state == GameState.Playing);
            UpdateSubtitle();
            UpdateOverlays(cinematic || driving);
            if (cinematic || Time.deltaTime <= 0f) return;

            smokeCooldown -= Time.deltaTime;
            if (input.ExternalControls && !driving) input.SetMove(joystick.Value);
            if (driving) speedometer.Refresh(world.Lead);

            roster.Refresh();
            readout.Refresh(weapons);
            UpdateButtons(director);
            UpdateNavigation(world);

            healthBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(health.Health / health.maxHealth), 1f);
            healthBar.color = health.Health < health.maxHealth * 0.35f ? UIKit.Bad : UIKit.Good;
            ReadKeys(director);
        }

        private void ReadKeys(MissionDirector director)
        {
#if ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR || UNITY_STANDALONE)
            if (Input.GetKeyDown(KeyCode.T) && RadioTime) Special();
            if (Input.GetKeyDown(KeyCode.X) && !RadioTime) Special();
            if (Input.GetKeyDown(KeyCode.Return) && director.CanSkipCinematic) director.SkipCinematic();
#endif
        }

        private void UpdateButtons(MissionDirector director)
        {
            bool radio = RadioTime;
            special.SetIcon(radio ? Icon.Radio : Icon.Smoke);
            specialCount.text = radio ? string.Empty : smoke.ToString();
            string action = interaction != null ? interaction.Prompt : string.Empty;
            context.SetIcon(string.IsNullOrEmpty(action) ? Icon.Reload : Icon.Hand);
            context.SetAccent(string.IsNullOrEmpty(action) ? UIKit.Line : UIKit.Good);
            prompt.text = radio ? "Telsiz düğmesine basın"
                : director.IsWaitingFor(MissionSignal.SquadOrderedToBoard) ? "Sol üst: 1 Komutan  ▶  Araca Bin / İn"
                : action;
        }

        private void UpdateSubtitle()
        {
            RadioDialogueSystem radio = RadioDialogueSystem.Instance;
            DialogueLine line = radio != null ? radio.CurrentLine : null;
            subtitle.text = line != null ? $"{line.speaker}: {line.text}" : string.Empty;
            // Sinematikte ortak HUD gizli olduğundan altyazı güvenli alana taşınır.
            Transform wanted = common.gameObject.activeSelf ? common : safe;
            if (subtitle.transform.parent != wanted) subtitle.transform.SetParent(wanted, false);
        }

        private void UpdateOverlays(bool hideCrosshair)
        {
            float delta = Time.deltaTime;
            if (health.Health < lastHealth - 0.5f) hurt = Mathf.Min(0.45f, hurt + 0.2f);
            lastHealth = health.Health;
            hurt = Mathf.MoveTowards(hurt, health.Health < health.maxHealth * 0.3f ? 0.18f : 0f, delta * 0.5f);
            vignette.color = new Color(0.6f, 0.02f, 0.02f, hurt);

            hitTimer -= delta;
            crosshair.enabled = !hideCrosshair && health.IsAlive;
            hitMarker.enabled = !hideCrosshair && hitTimer > 0f;
            float spread = weapons != null ? weapons.Spread : 0f;
            crosshair.rectTransform.sizeDelta = Vector2.one * (40f + spread * 14f);
        }

        private void UpdateNavigation(MissionPopulator world)
        {
            Camera view = Camera.main;
            if (view == null) return;

            float heading = view.transform.eulerAngles.y;
            Transform focus = MissionAnchor.PlayerFocus != null ? MissionAnchor.PlayerFocus : player.transform;
            Vector3? objective = world.TryGetObjective(out Vector3 target) ? target : (Vector3?)null;
            float? bearing = null;
            if (objective.HasValue)
            {
                Vector3 to = objective.Value - focus.position;
                bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }

            compass.Refresh(heading, bearing);
            Vector3? heli = world.Helicopter != null && world.Helicopter.gameObject.activeSelf
                ? world.Helicopter.transform.position : (Vector3?)null;
            radar.Refresh(focus.position, heading, world.PatrolVan.position, heli, objective);

            marker.enabled = objective.HasValue;
            markerDistance.enabled = objective.HasValue;
            if (!objective.HasValue) return;

            Vector3 point = view.WorldToViewportPoint(objective.Value + Vector3.up * 2.2f);
            if (point.z < 0f)
            {
                point.x = point.x > 0.5f ? 0.05f : 0.95f;
                point.y = 0.5f;
            }

            Rect area = common.rect;
            marker.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(point.x, 0.05f, 0.95f) * area.width,
                Mathf.Clamp(point.y, 0.12f, 0.82f) * area.height);
            markerDistance.text = Mathf.RoundToInt(Vector3.Distance(focus.position, objective.Value)) + " m";
        }
    }
}
