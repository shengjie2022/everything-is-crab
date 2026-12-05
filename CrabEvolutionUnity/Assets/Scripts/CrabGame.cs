using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UiText = UnityEngine.UI.Text;

namespace CrabEvolution
{
    public sealed class CrabGame : MonoBehaviour
    {
        private enum Screen { Title, Playing, Evolution, Choice, EcologyChoice, Pause, Result, GeneBank }
        private sealed class Enemy
        {
            public GameObject Object;
            public Vector2 Position, Wander;
            public Vector2 ChargeDirection;
            public float Hp, MaxHp, Speed, Damage, Armor, AttackClock, TurnClock, Flash, AlertTime;
            public float BleedTime, PoisonTime, InkSlowTime, StaggerTime;
            public int BleedStacks, PoisonStacks;
            public bool Moving;
            public float BossSkillClock, BossWindup, BossCharge;
            public float BossPulseClock, BossPulseWindup;
            public float WakeClock, PulseClock, PulseWindup;
            public float SpecialClock, SpecialWindup;
            public Vector2 SpecialDirection;
            public GameObject SpecialTelegraph;
            public float AnimationClock, AttackPose;
            public float VisualScale;
            public int Kind;
            public bool Boss, BossSecondPhase;
            public GameObject Telegraph;
            public GameObject PulseTelegraph;
        }
        private sealed class Pickup
        {
            public GameObject Object;
            public Vector2 Position;
            public bool Fruit;
            public int OriginKind;
            public float Life, BiteClock;
            public int BitesLeft;
        }
        private sealed class Spark
        {
            public GameObject Object;
            public Vector2 Velocity;
            public float Life;
        }
        private sealed class FloatingLabel
        {
            public Vector2 Position;
            public string Value;
            public Color Tint;
            public float Life;
        }
        private sealed class InkCloud
        {
            public GameObject Object;
            public Vector2 Position;
            public float Life;
        }
        private sealed class Shockwave
        {
            public GameObject Object;
            public Vector2 Position, Direction;
            public float Life;
        }

        private const float WorldHalfWidth = 48f, WorldHalfHeight = 32f;
        // Creature coordinates were authored in a 64 px space. Give limbs room to extend
        // beyond that space before trimming the final sprite to its visible bounds.
        private const int CreatureCanvasSize = 96;
        private const int CreatureCanvasPadding = 16;
        private static readonly float[] EnemyVisualSizes = {
            1.08f, .96f, 1.49f,
            1.16f, 1.21f, 1.61f,
            1.12f, 1.07f, 1.78f,
            1.09f, 1.43f, 1.76f
        };
        private const float BossVisualSize = 3.4f;
        private readonly List<Enemy> enemies = new List<Enemy>();
        private readonly List<Pickup> pickups = new List<Pickup>();
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly List<FloatingLabel> floatingLabels = new List<FloatingLabel>();
        private readonly List<InkCloud> inkClouds = new List<InkCloud>();
        private readonly List<Shockwave> shockwaves = new List<Shockwave>();
        private readonly HashSet<string> unlocked = new HashSet<string>();
        private readonly List<string> unlockHistory = new List<string>();
        private readonly List<EvolutionNode> offers = new List<EvolutionNode>();
        private readonly HashSet<int> visited = new HashSet<int>();
        private readonly int[] foodAffinity = new int[5];
        private readonly int[] choicesByMinute = new int[7];
        private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private readonly Sprite[][] enemyFrames = new Sprite[12][];
        private Sprite[] playerFrames, bossFrames;
        private readonly List<GameObject> scenery = new List<GameObject>();
        private Camera worldCamera;
        private GameObject playerObject;
        private SpriteRenderer playerRenderer;
        private Font font;
        private GUIStyle label, small, heading, title, button, muted, tiny, enemyName;
        private Canvas uiCanvas;
        private RectTransform uiRoot, uiParent, uiViewport, uiScrollContent;
        private readonly List<Image> uiImages = new List<Image>();
        private readonly List<UiText> uiTexts = new List<UiText>();
        private readonly List<Button> uiButtons = new List<Button>();
        private int usedImages, usedTexts, usedButtons;
        private string queuedUiAction;
        private AudioSource sfxSource;
        private AudioClip hitSound, hurtSound, skillSound, evolutionSound;
        private Screen screen = Screen.Title;
        private Vector2 playerPosition, direction = Vector2.right, evolutionScroll;
        private float hp, maxHp, attack, defense, speed, regeneration, xp, xpTarget, evoPoints, scent, bossSurvival;
        private float elapsed, attackClock, dashClock, dashTime, invulnerable;
        private float guardTime, shotClock;
        private float parryWindow;
        private float shakeTime, shakePower;
        private float buildSkillClock;
        private float playerAnimationClock, playerAttackPose;
        private float feastTime;
        private int feastStacks;
        private float deepExposure, diveTime, waterWakeClock;
        private float playerVenomTime, playerChillTime;
        private float spawnClock, fruitClock, notificationClock;
        private float nextEcologyEvent, ecologyEventTime;
        private bool ecologyEventWarned;
        private string ecologyEventName = "";
        private Enemy coastEncounterTarget;
        private int coastEncounterKind, coastEncounterStatus, reefPulls, coastDecision;
        private float coastEncounterDeadline;
        private bool returnSchoolSeen;
        private int level, crab, kills, consumed, bankPoints, bankHp, bankAttack, pendingChoices;
        private int totalExperience, buildSkillUses;
        private int firstChoiceSecond, ecologyEventsTriggered, bossPulseHits, bossPulseDodges;
        private bool bossSpawned, zeroBonus, immortalitySpent, hasHit, hasResource, hasEvolved, victoryBySurvival;
        private bool coastChoiceTaken, coastChoiceRequired;
        private int lastWaterDepth;
        private string lastDamageSource = "";
        private string selectedSkillStyle = "";
        private string notification = "", resultTitle = "", resultBody = "";
        private Enemy boss;
        private Color palette = new Color(.66f, .97f, .88f);
        private string capturePath;
        private string captureSequenceDirectory;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            worldCamera = Camera.main;
            if (worldCamera == null)
            {
                var cameraObject = new GameObject("World Camera");
                worldCamera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = 8.5f;
            worldCamera.backgroundColor = new Color(.035f, .06f, .075f);
            worldCamera.transform.position = new Vector3(0, 0, -10);
            var audioObject = new GameObject("Combat audio");
            sfxSource = audioObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false; sfxSource.spatialBlend = 0; sfxSource.volume = .36f;
            hitSound = MakeTone("Hit", 480f, 210f, .10f, .6f);
            hurtSound = MakeTone("Hurt", 175f, 75f, .18f, .7f);
            skillSound = MakeTone("Skill", 640f, 280f, .22f, .5f);
            evolutionSound = MakeTone("Evolution", 300f, 680f, .35f, .45f);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 16);
            BuildSprites(); BuildWorld(); LoadBank();
            Create2DCanvas();
            playerObject = MakeSpriteObject("Player", sprites["player"], Vector2.zero, 5, 1.1f);
            playerRenderer = playerObject.GetComponent<SpriteRenderer>();
            playerObject.SetActive(false);
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-crab-smoke")) RunSmokeCheck();
            int exportIndex = Array.IndexOf(args, "-crab-art-export");
            if (exportIndex >= 0 && exportIndex + 1 < args.Length) ExportArt(args[exportIndex + 1]);
            int terrainIndex = Array.IndexOf(args, "-crab-terrain-export");
            if (terrainIndex >= 0 && terrainIndex + 1 < args.Length) ExportTerrain(args[terrainIndex + 1]);
            int motionIndex = Array.IndexOf(args, "-crab-motion-export");
            if (motionIndex >= 0 && motionIndex + 1 < args.Length)
            {
                StartRun();
                ExportMotion(motionIndex < args.Length - 1 ? args[motionIndex + 1] : "");
            }
            int buildIndex = Array.IndexOf(args, "-crab-build-export");
            if (buildIndex >= 0 && buildIndex + 1 < args.Length)
                ExportBuildArt(args[buildIndex + 1]);
            int captureIndex = Array.IndexOf(args, "-crab-capture");
            if (captureIndex >= 0 && captureIndex + 1 < args.Length)
            {
                capturePath = args[captureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                StartCoroutine(CaptureAfterFrame());
            }
            int titleCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-title");
            if (titleCaptureIndex >= 0 && titleCaptureIndex + 1 < args.Length)
            {
                capturePath = args[titleCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                screen = Screen.Title;
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int treeCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-tree");
            if (treeCaptureIndex >= 0 && treeCaptureIndex + 1 < args.Length)
            {
                capturePath = args[treeCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                screen = Screen.Evolution;
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int sequenceIndex = Array.IndexOf(args, "-crab-capture-sequence");
            if (sequenceIndex >= 0 && sequenceIndex + 1 < args.Length)
            {
                captureSequenceDirectory = args[sequenceIndex + 1];
                Directory.CreateDirectory(captureSequenceDirectory);
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                StartCoroutine(CaptureSequence());
            }
            int choiceCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-choice");
            if (choiceCaptureIndex >= 0 && choiceCaptureIndex + 1 < args.Length)
            {
                capturePath = args[choiceCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                Unlock(CrabData.ById["v_spine"]);
                Unlock(CrabData.ById["v_fang"]);
                coastChoiceTaken = true;
                pendingChoices = 1;
                OpenNextChoice();
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int coastCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-coast");
            if (coastCaptureIndex >= 0 && coastCaptureIndex + 1 < args.Length)
            {
                capturePath = args[coastCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                coastChoiceRequired = true;
                pendingChoices = 1;
                OpenNextChoice();
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int eventCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-event");
            if (eventCaptureIndex >= 0 && eventCaptureIndex + 1 < args.Length)
            {
                capturePath = args[eventCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                TriggerEcologyEvent(3);
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int bossCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-boss");
            if (bossCaptureIndex >= 0 && bossCaptureIndex + 1 < args.Length)
            {
                capturePath = args[bossCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                SpawnBoss();
                boss.Position = playerPosition + Vector2.right * 3.2f;
                boss.Object.transform.position = boss.Position;
                boss.BossPulseClock = 0;
                UpdateBossPulse(boss, .02f);
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int routeCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-route");
            if (routeCaptureIndex >= 0 && routeCaptureIndex + 1 < args.Length)
            {
                capturePath = args[routeCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun(); coastChoiceRequired = true; pendingChoices = 1; OpenNextChoice();
                ChooseEvolution(CrabData.ById["m_tidefin"]);
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int decisionCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-decision");
            if (decisionCaptureIndex >= 0 && decisionCaptureIndex + 1 < args.Length)
            {
                capturePath = args[decisionCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun(); elapsed = 65f; UpdateEcologyEvent(0);
                StartCoroutine(CaptureGuiAfterFrame());
            }
            int predatorCaptureIndex = Array.IndexOf(args, "-crab-ui-capture-predator");
            if (predatorCaptureIndex >= 0 && predatorCaptureIndex + 1 < args.Length)
            {
                capturePath = args[predatorCaptureIndex + 1];
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(capturePath)));
                UnityEngine.Screen.SetResolution(1280, 720, false);
                StartRun();
                playerPosition = new Vector2(9f, 12f);
                playerObject.transform.position = playerPosition;
                worldCamera.transform.position = new Vector3(playerPosition.x, playerPosition.y, -10);
                SpawnEnemy(playerPosition + Vector2.right * 2.5f, false, 5);
                var scorpion = enemies.Last();
                scorpion.SpecialClock = 0;
                UpdateEnemySpecial(scorpion, .02f, 2.5f, playerPosition - scorpion.Position, false);
                scorpion.SpecialWindup = 1.4f;
                StartCoroutine(CaptureGuiAfterFrame());
            }
        }

        private void RunSmokeCheck()
        {
            StartRun();
            SpawnPickup(playerPosition, false);
            UpdatePickups(.5f); UpdatePickups(.5f); UpdatePickups(.5f);
            Debug.Log("[CrabSmoke] auto-food=" + consumed + " scent=" + scent);
            Gain(100, 0);
            Debug.Log("[CrabSmoke] offers=" + offers.Count + " screen=" + screen);
            bool coastalOffers = offers.Any(node => node.Id == "m_tidefin") &&
                offers.Any(node => node.Id == "a_reefclaw");
            Debug.Log("[CrabSmoke] coastal-offers=" + coastalOffers +
                " depths=" + WaterDepthAt(new Vector2(10f, -13f)) + "/" +
                WaterDepthAt(new Vector2(15f, -13f)) + "/" +
                WaterDepthAt(new Vector2(30f, -13f)));
            var originalPosition = playerPosition;
            playerPosition = new Vector2(30f, -13f);
            float beforePressure = hp;
            UpdateCoast(4.1f);
            Debug.Log("[CrabSmoke] deep-pressure=" + (hp < beforePressure));
            var fin = offers.FirstOrDefault(node => node.Id == "m_tidefin");
            if (fin != null) ChooseEvolution(fin);
            float beforeFin = hp;
            UpdateCoast(5f);
            Debug.Log("[CrabSmoke] fin-adapts=" + (Mathf.Abs(hp - beforeFin) < .01f) +
                " paths-exclusive=" + !CanUnlock(CrabData.ById["a_reefclaw"]));
            playerPosition = originalPosition;
            Debug.Log("[CrabSmoke] evolutions=" + (unlocked.Count - 1) + " screen=" + screen);
            UpdateEnemies(.016f);
            Debug.Log("[CrabSmoke] ecology-step=" + enemies.Count);
            SpawnEnemy(new Vector2(20, 20), false);
            var testPrey = enemies.Last(); testPrey.Kind = 0; testPrey.Speed = 0; testPrey.Hp = 1;
            SpawnEnemy(new Vector2(20.2f, 20), false);
            var testPredator = enemies.Last(); testPredator.Kind = 2; testPredator.Speed = 0; testPredator.AttackClock = 0;
            int killsBeforePredation = kills;
            UpdateEnemies(.016f);
            Debug.Log("[CrabSmoke] predation=" + (!enemies.Contains(testPrey) && pickups.Any(food => !food.Fruit)) +
                " player-kills-unchanged=" + (kills == killsBeforePredation));
            SpawnPickup(new Vector2(25, 25), false);
            var carrion = pickups.Last();
            SpawnEnemy(new Vector2(25.2f, 25), false);
            var scavenger = enemies.Last(); scavenger.Kind = 1; scavenger.Speed = 0; scavenger.AttackClock = 0;
            int bitesBefore = carrion.BitesLeft;
            UpdateEnemies(.016f);
            Debug.Log("[CrabSmoke] scavenger-feeds=" + (carrion.BitesLeft < bitesBefore));
            var baseArt = MakeCreatureSprite(new Color(.4f,.8f,.7f), 0);
            var evolvedArt = MakeCreatureSprite(new Color(.4f,.8f,.7f), 1, true, false, false,
                new HashSet<string> { "a_claw1", "a_shell", "m_tent", "m_ink" });
            Debug.Log("[CrabSmoke] visual-traits=" +
                !baseArt.texture.GetPixels32().SequenceEqual(evolvedArt.texture.GetPixels32()) +
                " coastal-forms=" + !sprites["form_tidefin"].texture.GetPixels32().SequenceEqual(
                    sprites["form_reefclaw"].texture.GetPixels32()) +
                " named-species=" + (CrabData.CreatureNames.Length == 12));
            SpawnBoss();
            Debug.Log("[CrabSmoke] timed-boss=" + (bossSpawned && boss != null));
            StartRun();
            coastChoiceRequired = true; pendingChoices = 1; OpenNextChoice();
            Debug.Log("[CrabSmoke] required-coast-choice=" +
                (offers.Count == 2 && offers.Any(node => node.Id == "m_tidefin") &&
                offers.Any(node => node.Id == "a_reefclaw")));
            ChooseEvolution(CrabData.ById["a_reefclaw"]);
            var animatedFish = enemies.First(enemy => enemy.Kind == 9);
            animatedFish.AnimationClock = 1.1f;
            UpdateEnemies(.016f);
            bool enemyRender = animatedFish.Object.GetComponent<SpriteRenderer>().sprite != enemyFrames[9][0];
            playerPosition = new Vector2(17f, -13f); direction = Vector2.right;
            SpawnEnemy(new Vector2(18.5f, -13f), false, 9);
            var targetFish = enemies.Last();
            targetFish.Hp = targetFish.MaxHp = 200;
            float beforePull = targetFish.Position.x;
            Attack();
            Debug.Log("[CrabSmoke] reef-pull=" + (targetFish.Position.x < beforePull) +
                " reef-exclusive=" + !CanUnlock(CrabData.ById["m_tidefin"]));
            var staticKinds = Enumerable.Range(0, enemyFrames.Length).Where(kind =>
                enemyFrames[kind][0].texture.GetPixels32().SequenceEqual(
                    enemyFrames[kind][1].texture.GetPixels32()) ||
                enemyFrames[kind][0].texture.GetPixels32().SequenceEqual(
                    enemyFrames[kind][4].texture.GetPixels32())).ToArray();
            bool enemyMotion = staticKinds.Length == 0;
            bool playerMotion = !playerFrames[0].texture.GetPixels32().SequenceEqual(
                playerFrames[1].texture.GetPixels32()) &&
                !playerFrames[0].texture.GetPixels32().SequenceEqual(playerFrames[4].texture.GetPixels32());
            UpdatePlayerAnimation(.016f, false);
            bool attackRender = playerRenderer.sprite == playerFrames[4];
            playerAttackPose = 0;
            UpdatePlayerAnimation(.2f, true);
            Debug.Log("[CrabSmoke] enemy-motion=" + enemyMotion +
                " static-kinds=" + string.Join(",", staticKinds.Select(kind => CrabData.CreatureNames[kind])) +
                " player-motion=" + playerMotion +
                " animated-render=" + (playerRenderer.sprite != playerFrames[0]) +
                " enemy-render=" + enemyRender + " attack-render=" + attackRender);
            Color comparisonColor = new Color(.55f, .7f, .75f);
            bool distinctHermits = !MakeEnemySprite(1, comparisonColor).texture.GetPixels32().SequenceEqual(
                MakeEnemySprite(4, comparisonColor).texture.GetPixels32()) &&
                !MakeEnemySprite(4, comparisonColor).texture.GetPixels32().SequenceEqual(
                MakeEnemySprite(10, comparisonColor).texture.GetPixels32());
            bool readableSizes = EnemyVisualSizes.Length == CrabData.CreatureNames.Length &&
                EnemyVisualSizes[2] > EnemyVisualSizes[0] &&
                EnemyVisualSizes[5] > EnemyVisualSizes[3] &&
                EnemyVisualSizes[11] > EnemyVisualSizes[9] &&
                BossVisualSize > EnemyVisualSizes.Max();
            Debug.Log("[CrabSmoke] species-detail=" + distinctHermits +
                " size-hierarchy=" + readableSizes +
                " rendered-scales=" + (enemies.All(enemy =>
                    Mathf.Abs(enemy.Object.transform.localScale.x - enemy.VisualScale) < .06f)));
            StartRun();
            bool softStart = CurrentFormName() == "软体幼体" &&
                HasClearSpriteBorder(sprites["player"]) &&
                HasClearSpriteBorder(sprites["crab"]) &&
                !playerFrames[0].texture.GetPixels32().SequenceEqual(sprites["crab"].texture.GetPixels32());
            var larvaPixels = playerFrames[0].texture.GetPixels32();
            int larvaWidth = playerFrames[0].texture.width;
            int larvaHeight = playerFrames[0].texture.height;
            int minX = larvaWidth, minY = larvaHeight, maxX = 0, maxY = 0;
            for (int y = 0; y < larvaHeight; y++) for (int x = 0; x < larvaWidth; x++)
                if (larvaPixels[y * larvaWidth + x].a > 0)
                {
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
            bool elongatedLarva = maxY - minY > (maxX - minX) * 1.3f;
            bool clearCreatureEdges = playerFrames.All(HasClearSpriteBorder) &&
                bossFrames.All(HasClearSpriteBorder) &&
                enemyFrames.All(frames => frames.All(HasClearSpriteBorder)) &&
                sprites.Where(entry => entry.Key == "crab" || entry.Key.StartsWith("form_"))
                    .All(entry => HasClearSpriteBorder(entry.Value));
            Debug.Log("[CrabSmoke] soft-start=" + softStart +
                " elongated-larva=" + elongatedLarva +
                " clear-creature-edges=" + clearCreatureEdges +
                " base-name=" + CrabData.ById["base"].Name +
                " first-form=" + CurrentFormName());
            RunBuildSmokeCheck();
            screen = Screen.Title;
            LateUpdate();
            bool canvasReady = worldCamera.orthographic && uiCanvas != null &&
                uiCanvas.renderMode == RenderMode.ScreenSpaceCamera && usedButtons >= 2;
            if (canvasReady)
            {
                var pointer = new PointerEventData(EventSystem.current) {
                    button = PointerEventData.InputButton.Left
                };
                ExecuteEvents.Execute(uiButtons[0].gameObject, pointer,
                    ExecuteEvents.pointerClickHandler);
            }
            LateUpdate();
            bool canvasStartButton = screen == Screen.Playing;
            screen = Screen.Evolution;
            LateUpdate();
            bool canvasTree = uiViewport.gameObject.activeSelf && usedTexts > 0;
            Debug.Log("[CrabSmoke] canvas-2d=" + canvasReady +
                " start-button=" + canvasStartButton + " tree-scroll=" + canvasTree);
            Application.Quit();
        }

        private void RunBuildSmokeCheck()
        {
            StartRun();
            Unlock(CrabData.ById["v_spine"]);
            Unlock(CrabData.ById["v_fang"]);
            Unlock(CrabData.ById["v_toxin_sac"]);
            SpawnEnemy(playerPosition + Vector2.right * 1.1f, false, 9);
            var poisoned = enemies.Last(); poisoned.Hp = poisoned.MaxHp = 500;
            direction = Vector2.right;
            Attack(); Attack();
            float poisonHp = poisoned.Hp;
            UpdateEnemies(.2f);
            SpawnEnemy(poisoned.Position + Vector2.right * 1.5f, false, 9);
            var nearby = enemies.Last(); nearby.Hp = nearby.MaxHp = 500;
            bool poisonTick = poisoned.PoisonStacks == 2 && poisoned.Hp < poisonHp;
            Kill(poisoned);
            bool poisonSpread = nearby.PoisonStacks > 0;

            StartRun();
            Unlock(CrabData.ById["s_crystal"]);
            Unlock(CrabData.ById["s_mirror_shell"]);
            Unlock(CrabData.ById["a_shell"]);
            SpawnEnemy(playerPosition + Vector2.right * .6f, false, 2);
            var reflector = enemies.Last(); reflector.Speed = 0; reflector.AttackClock = 0;
            float reflectedHp = reflector.Hp;
            guardTime = .85f; invulnerable = 0;
            UpdateEnemies(.016f);
            bool reflection = reflector.Hp < reflectedHp - 4f && reflector.StaggerTime > 0;
            StartRun();
            Unlock(CrabData.ById["s_crystal"]);
            SpawnEnemy(playerPosition + Vector2.right * .6f, false, 2);
            var parryTarget = enemies.Last(); parryTarget.Speed = 0; parryTarget.AttackClock = 0;
            float parryHp = parryTarget.Hp, playerHp = hp;
            UseBuildSkill(); invulnerable = 0;
            UpdateEnemies(.016f);
            bool timedParry = parryWindow <= 0 && parryTarget.StaggerTime > .7f &&
                parryTarget.Hp < parryHp - 12f && hp > playerHp - 2f;

            StartRun();
            Unlock(CrabData.ById["v_spine"]);
            Unlock(CrabData.ById["v_claw"]);
            Unlock(CrabData.ById["v_hemorrhage"]);
            SpawnEnemy(playerPosition + Vector2.right * 1.1f, false, 9);
            var bleeding = enemies.Last(); bleeding.Hp = bleeding.MaxHp = 500;
            direction = Vector2.right;
            float hpBefore = bleeding.Hp;
            Attack();
            float firstHit = hpBefore - bleeding.Hp;
            hpBefore = bleeding.Hp;
            Attack();
            bool bleedCombo = bleeding.BleedStacks == 2 && hpBefore - bleeding.Hp > firstHit;

            StartRun();
            Unlock(CrabData.ById["m_tent"]);
            Unlock(CrabData.ById["m_ink"]);
            Unlock(CrabData.ById["m_smoke_grasp"]);
            SpawnEnemy(playerPosition + Vector2.right, false, 9);
            var inkTarget = enemies.Last(); inkTarget.Hp = inkTarget.MaxHp = 500;
            CreateInkCloud(playerPosition);
            float inkHp = inkTarget.Hp;
            UpdateInk(.5f);
            bool inkControl = inkTarget.Hp < inkHp && inkTarget.InkSlowTime > 0;

            StartRun();
            Unlock(CrabData.ById["s_absorb"]);
            Unlock(CrabData.ById["s_gorge"]);
            SpawnPickup(playerPosition, false);
            EatBite(pickups.Last());
            bool feast = feastStacks == 1 && feastTime > 0 && scent > 0;
            StartRun();
            Unlock(CrabData.ById["s_crystal"]);
            RollOffers();
            bool guidedChoice = offers.Any(node => BuildStyle(node.Id) == "反伤") &&
                offers.Count == 3;
            Debug.Log("[CrabSmoke] poison-stack=" + poisonTick + " poison-spread=" + poisonSpread +
                " reflect-guard=" + reflection + " timed-parry=" + timedParry +
                " bleed-combo=" + bleedCombo +
                " ink-control=" + inkControl + " feast-buff=" + feast +
                " guided-choice=" + guidedChoice);

            StartRun();
            Gain(45, 0);
            bool fasterFirstChoice = level == 2 && xpTarget == 91 && pendingChoices == 1;
            StartRun();
            SpawnPickup(playerPosition, true);
            xp = 35;
            var affinityFruit = pickups.Last();
            EatBite(affinityFruit); EatBite(affinityFruit);
            bool affinityWorks = foodAffinity[4] == 1 && screen == Screen.Choice &&
                OfferWeight(CrabData.ById["s_absorb"]) > OfferWeight(CrabData.ById["a_shell"]);

            StartRun();
            Unlock(CrabData.ById["v_spine"]); Unlock(CrabData.ById["v_fang"]);
            SpawnEnemy(playerPosition + Vector2.right * 1.5f, false, 9);
            var skillTarget = enemies.Last(); skillTarget.Hp = skillTarget.MaxHp = 500;
            direction = Vector2.right; UseBuildSkill();
            bool poisonSkill = skillTarget.PoisonStacks >= 2 && buildSkillClock > 0;
            StartRun();
            Unlock(CrabData.ById["s_crystal"]); UseBuildSkill();
            bool guardSkill = guardTime >= 1.4f;
            StartRun();
            Unlock(CrabData.ById["v_spine"]); Unlock(CrabData.ById["v_claw"]);
            SpawnEnemy(playerPosition + Vector2.right * 1.5f, false, 9);
            var pounceTarget = enemies.Last(); pounceTarget.Hp = pounceTarget.MaxHp = 500;
            direction = Vector2.right; UseBuildSkill();
            bool bleedSkill = pounceTarget.BleedStacks > 0 && playerPosition.x > 12f;
            StartRun();
            Unlock(CrabData.ById["m_tent"]); Unlock(CrabData.ById["m_ink"]);
            UseBuildSkill();
            bool inkSkill = inkClouds.Count > 0 && buildSkillClock > 0;
            StartRun();
            Unlock(CrabData.ById["s_absorb"]); Unlock(CrabData.ById["s_gorge"]);
            float feastHp = hp; UseBuildSkill();
            bool feastSkill = feastStacks >= 2 && scent > 0 && hp < feastHp;
            StartRun();
            Unlock(CrabData.ById["s_crystal"]);
            Unlock(CrabData.ById["v_spine"]); Unlock(CrabData.ById["v_fang"]);
            bool firstSkillKept = selectedSkillStyle == "反伤";
            CycleBuildSkill();
            bool manualSkillSwitch = selectedSkillStyle == "毒蚀" && BuildSkillName() == "毒刺喷射";
            Debug.Log("[CrabSmoke] pacing=" + fasterFirstChoice + " affinity=" + affinityWorks +
                " poison-skill=" + poisonSkill + " guard-skill=" + guardSkill +
                " bleed-skill=" + bleedSkill + " ink-skill=" + inkSkill +
                " feast-skill=" + feastSkill + " skill-kept=" + firstSkillKept +
                " skill-switch=" + manualSkillSwitch + " nodes=" + CrabData.Nodes.Length);

            StartRun();
            SpawnEnemy(playerPosition + Vector2.right * 1.3f, false, 2);
            var vineCrab = enemies.Last(); vineCrab.SpecialClock = 0;
            float vineHp = hp;
            UpdateEnemySpecial(vineCrab, .02f, 1.3f, playerPosition - vineCrab.Position, false);
            bool vineWarning = vineCrab.SpecialWindup > 0 && vineCrab.SpecialTelegraph != null;
            UpdateEnemySpecial(vineCrab, .7f, 1.3f, playerPosition - vineCrab.Position, false);
            bool vinePounce = hp < vineHp && vineCrab.SpecialTelegraph == null;
            StartRun();
            SpawnEnemy(playerPosition + Vector2.right * 2.2f, false, 5);
            var scorpion = enemies.Last(); scorpion.SpecialClock = 0;
            UpdateEnemySpecial(scorpion, .02f, 2.2f, playerPosition - scorpion.Position, false);
            bool stingWarning = scorpion.SpecialTelegraph != null;
            UpdateEnemySpecial(scorpion, .9f, 2.2f, playerPosition - scorpion.Position, false);
            bool stingVenom = playerVenomTime > 0;
            StartRun();
            SpawnEnemy(playerPosition + Vector2.right * 2f, false, 8);
            var frostBeast = enemies.Last(); frostBeast.SpecialClock = 0;
            UpdateEnemySpecial(frostBeast, .02f, 2f, playerPosition - frostBeast.Position, false);
            bool frostWarning = frostBeast.SpecialTelegraph != null;
            UpdateEnemySpecial(frostBeast, 1.05f, 2f, playerPosition - frostBeast.Position, false);
            bool frostChill = playerChillTime > 0;
            Debug.Log("[CrabSmoke] vine-warning=" + vineWarning + " vine-pounce=" + vinePounce +
                " sting-warning=" + stingWarning + " sting-venom=" + stingVenom +
                " frost-warning=" + frostWarning + " frost-chill=" + frostChill);
            StartRun();
            int foodBeforeEvent = pickups.Count;
            TriggerEcologyEvent(0);
            bool forestEvent = pickups.Count == foodBeforeEvent + 4 && ecologyEventTime > 0;
            StartRun();
            int meatBeforeEvent = pickups.Count(food => !food.Fruit);
            TriggerEcologyEvent(1);
            bool desertEvent = enemies.Any(enemy => enemy.Kind == 5) &&
                pickups.Count(food => !food.Fruit) == meatBeforeEvent + 2;
            StartRun();
            TriggerEcologyEvent(2);
            bool iceEvent = enemies.Any(enemy => enemy.Kind == 8 && enemy.StaggerTime > 0);
            StartRun();
            TriggerEcologyEvent(3);
            bool coastEvent = enemies.Count(enemy => enemy.Kind == 9) == 6 &&
                enemies.Where(enemy => enemy.Kind == 9).All(enemy => WaterDepthAt(enemy.Position) > 0);
            StartRun();
            SpawnBoss();
            boss.Position = playerPosition + Vector2.right * 2f;
            boss.Object.transform.position = boss.Position;
            boss.BossPulseClock = 0;
            float pulseHp = hp;
            bool pulseStarted = UpdateBossPulse(boss, .02f) && boss.PulseTelegraph != null;
            UpdateBossPulse(boss, 1f);
            bool pulseHit = hp < pulseHp && boss.PulseTelegraph == null;
            Debug.Log("[CrabSmoke] events=" + forestEvent + "/" + desertEvent + "/" +
                iceEvent + "/" + coastEvent + " boss-pulse=" + pulseStarted + "/" + pulseHit);
            StartRun();
            coastChoiceRequired = true; pendingChoices = 1; OpenNextChoice();
            ChooseEvolution(CrabData.ById["m_tidefin"]);
            bool finTrial = coastEncounterStatus == 1 && coastEncounterKind == 1 &&
                coastEncounterTarget != null;
            Kill(coastEncounterTarget);
            bool finReward = coastEncounterStatus == 2 && coastEncounterTarget == null;
            StartRun();
            coastChoiceRequired = true; pendingChoices = 1; OpenNextChoice();
            ChooseEvolution(CrabData.ById["m_tidefin"]);
            var deepTarget = coastEncounterTarget;
            for (int i = 0; i < 120; i++) UpdateEnemies(.15f);
            bool deepChase = enemies.Contains(deepTarget) && WaterDepthAt(deepTarget.Position) == 2;
            StartRun();
            coastChoiceRequired = true; pendingChoices = 1; OpenNextChoice();
            ChooseEvolution(CrabData.ById["a_reefclaw"]);
            var reefTarget = coastEncounterTarget;
            bool reefTrial = coastEncounterStatus == 1 && coastEncounterKind == 2 && reefTarget != null;
            for (int i = 0; i < 100; i++) UpdateEnemies(.15f);
            bool shallowChase = enemies.Contains(reefTarget) && WaterDepthAt(reefTarget.Position) == 1;
            playerPosition = reefTarget.Position + Vector2.left * 1.2f;
            playerObject.transform.position = playerPosition;
            direction = Vector2.right;
            Attack(); Attack();
            bool reefReward = coastEncounterStatus == 2 && reefPulls >= 2;
            StartRun(); elapsed = 65f; UpdateEcologyEvent(0);
            bool decisionOpen = screen == Screen.EcologyChoice;
            ResolveCoastDecision(true);
            bool eatRisk = coastDecision == 1 && scent >= 40f &&
                enemies.Any(enemy => enemy.Kind == 11 && enemy.AlertTime > 0);
            StartRun(); elapsed = 65f; UpdateEcologyEvent(0);
            ResolveCoastDecision(false);
            elapsed = 110f; UpdateReturnSchool();
            bool releaseReturn = coastDecision == 2 && returnSchoolSeen &&
                pickups.Count(food => food.Fruit) >= 3;
            Debug.Log("[CrabSmoke] route-fin=" + finTrial + "/" + finReward +
                "/" + deepChase + " route-reef=" + reefTrial + "/" + reefReward +
                "/" + shallowChase +
                " coast-choice=" + decisionOpen + "/" + eatRisk + "/" + releaseReturn);
        }

        private void Update()
        {
            if (screen != Screen.Playing) return;
            var dt = Mathf.Min(Time.deltaTime, .05f);
            elapsed += dt; attackClock -= dt; dashClock -= dt; dashTime -= dt; invulnerable -= dt;
            guardTime -= dt; parryWindow -= dt; shotClock -= dt; buildSkillClock -= dt;
            playerVenomTime = Mathf.Max(0, playerVenomTime - dt);
            playerChillTime = Mathf.Max(0, playerChillTime - dt);
            if (playerVenomTime > 0) { hp -= 1.5f * dt; lastDamageSource = "荒棘蝎的尾毒"; }
            feastTime -= dt;
            if (feastTime <= 0) feastStacks = 0;
            notificationClock -= dt;
            HandleInput(dt);
            if (screen != Screen.Playing) return;
            UpdateEnemies(dt);
            if (screen != Screen.Playing) return;
            UpdatePickups(dt);
            if (screen != Screen.Playing) return;
            UpdateCoast(dt);
            if (screen != Screen.Playing) return;
            UpdateSparks(dt);
            UpdateFloatingLabels(dt);
            UpdateInk(dt);
            UpdateShockwaves(dt);
            if (screen != Screen.Playing) return;
            Spawn(dt);
            UpdateCoastEncounter();
            UpdateReturnSchool();
            UpdateEcologyEvent(dt);
            if (screen != Screen.Playing) return;
            scent = Mathf.Max(0, scent - dt * .28f);
            if (regeneration > 0 && hp > 0) hp = Mathf.Min(maxHp, hp + regeneration * dt * .28f);
            visited.Add(BiomeAt(playerPosition));
            if (elapsed >= 300f && !bossSpawned) SpawnBoss();
            if (elapsed >= 22f && !coastChoiceTaken && pendingChoices == 0 && screen == Screen.Playing)
            {
                coastChoiceRequired = true;
                pendingChoices = 1;
                OpenNextChoice();
                return;
            }
            if (boss != null) { bossSurvival += dt; if (bossSurvival >= 75f) { victoryBySurvival = true; EndRun(true); return; } }
            if (hp <= 0) EndRun(false);
            shakeTime = Mathf.Max(0, shakeTime - dt);
            Vector2 shake = shakeTime > 0 ? UnityEngine.Random.insideUnitCircle * shakePower *
                Mathf.Clamp01(shakeTime / .18f) : Vector2.zero;
            worldCamera.transform.position = Vector3.Lerp(worldCamera.transform.position,
                new Vector3(playerPosition.x + shake.x, playerPosition.y + shake.y, -10), Mathf.Min(1, dt * 5));
        }

        private void HandleInput(float dt)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { screen = Screen.Pause; return; }
            if (Input.GetKeyDown(KeyCode.Tab)) { screen = Screen.Evolution; return; }
            if (Input.GetKeyDown(KeyCode.E)) CycleBuildSkill();
            Vector2 movement = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (movement.sqrMagnitude > 1) movement.Normalize();
            var mouse = worldCamera.ScreenToWorldPoint(Input.mousePosition);
            var aimed = (Vector2)mouse - playerPosition;
            if (aimed.sqrMagnitude > .02f) direction = aimed.normalized;
            if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetMouseButtonDown(1)) && dashClock <= 0 && movement.sqrMagnitude > .01f)
            {
                dashTime = unlocked.Contains("v_wing") ? .32f : .22f;
                dashClock = 1.5f; invulnerable = Mathf.Max(invulnerable, dashTime);
                if (unlocked.Contains("m_tidefin") && WaterDepthAt(playerPosition) > 0)
                {
                    diveTime = .7f;
                    invulnerable = Mathf.Max(invulnerable, diveTime);
                    Emit(playerPosition, new Color(.68f, .95f, 1f), 15);
                }
                if (unlocked.Contains("a_shell")) guardTime = .85f;
                if (unlocked.Contains("m_ink")) CreateInkCloud(playerPosition);
                Emit(playerPosition, palette, 10);
            }
            float moveSpeed = (speed * .045f + 3.5f) * (1f + feastStacks * .06f);
            if (playerChillTime > 0) moveSpeed *= .72f;
            if (BiomeAt(playerPosition) == 2) moveSpeed *= .82f;
            int waterDepth = WaterDepthAt(playerPosition);
            if (waterDepth == 1) moveSpeed *= unlocked.Contains("m_tidefin") ? 1.15f :
                unlocked.Contains("a_reefclaw") ? 1.08f : .78f;
            if (waterDepth == 2) moveSpeed *= unlocked.Contains("m_tidefin") ? 1.12f : .47f;
            if (waterDepth == 0 && unlocked.Contains("m_tidefin")) moveSpeed *= .90f;
            playerPosition += movement * moveSpeed * (dashTime > 0 ? 2.8f : 1f) * dt;
            playerPosition.x = Mathf.Clamp(playerPosition.x, -WorldHalfWidth + 1, WorldHalfWidth - 1);
            playerPosition.y = Mathf.Clamp(playerPosition.y, -WorldHalfHeight + 1, WorldHalfHeight - 1);
            playerObject.transform.position = playerPosition;
            playerObject.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90);
            if ((Input.GetMouseButton(0) || Input.GetKey(KeyCode.J)) && attackClock <= 0) Attack();
            if (Input.GetKeyDown(KeyCode.Q) && buildSkillClock <= 0) UseBuildSkill();
            UpdatePlayerAnimation(dt, movement.sqrMagnitude > .01f);
            if (guardTime > 0 && playerRenderer != null)
                playerRenderer.color = Color.Lerp(Color.white, new Color(.44f, .91f, 1f), .55f);
        }

        private void UpdatePlayerAnimation(float dt, bool moving)
        {
            if (playerFrames == null) return;
            playerAttackPose = Mathf.Max(0, playerAttackPose - dt);
            playerAnimationClock += dt * (moving ? dashTime > 0 ? 15f : 8f : 1.6f);
            int frame = playerAttackPose > 0 ? 4 : moving ?
                Mathf.FloorToInt(playerAnimationClock) % 4 : Mathf.FloorToInt(playerAnimationClock) % 2 * 2;
            playerRenderer.sprite = playerFrames[frame];
            playerObject.transform.localScale = Vector3.one * (dashTime > 0 ? 1.18f : 1.1f);
        }

        private static float CoastlineAt(float y) => 12f + Mathf.Sin(y * .19f) * 2.2f + Mathf.Sin(y * .41f) * .8f;

        private int WaterDepthAt(Vector2 point)
        {
            if (BiomeAt(point) != 3) return 0;
            float shore = CoastlineAt(point.y);
            return point.x < shore ? 0 : point.x < shore + 8f ? 1 : 2;
        }

        private void UpdateCoast(float dt)
        {
            int depth = WaterDepthAt(playerPosition);
            diveTime = Mathf.Max(0, diveTime - dt);
            waterWakeClock -= dt;
            if (depth != lastWaterDepth)
            {
                if (depth == 2 && !unlocked.Contains("m_tidefin"))
                    Notify("深水会积累水压：返回浅滩，或选择潮鳍适应深水", 4.5f);
                else if (depth == 1 && lastWaterDepth == 0)
                    Notify("进入浅滩：鱼群会逃向深水，礁钳可在这里钳住猎物", 4f);
                lastWaterDepth = depth;
            }
            if (depth > 0 && waterWakeClock <= 0)
            {
                Emit(playerPosition - direction * .45f, new Color(.67f, .94f, 1f, .75f), diveTime > 0 ? 5 : 2);
                waterWakeClock = diveTime > 0 ? .12f : .38f;
            }
            if (depth == 2 && !unlocked.Contains("m_tidefin"))
            {
                deepExposure += dt;
                if (deepExposure >= 4f)
                {
                    deepExposure -= 1.8f;
                    hp -= 7f;
                    ShowPlayerDamage(7f);
                    lastDamageSource = "深水水压";
                    Emit(playerPosition, new Color(.66f, .81f, 1f), 12);
                }
            }
            else deepExposure = 0;
        }

        private void Attack()
        {
            playerAttackPose = .23f;
            if (diveTime > 0)
            {
                diveTime = 0;
                invulnerable = Mathf.Min(invulnerable, .12f);
            }
            attackClock = .40f;
            bool reefStrike = unlocked.Contains("a_reefclaw") && WaterDepthAt(playerPosition) == 1;
            float reach = 1.6f + (unlocked.Contains("m_tent") ? .5f : 0) +
                (unlocked.Contains("m_kraken") ? .5f : 0) + (reefStrike ? .45f : 0);
            ShowAttackArc(reach);
            Emit(playerPosition + direction * .8f, new Color(1f, .87f, .5f), 5);
            bool hit = false;
            bool firstHit = !hasHit;
            foreach (var enemy in enemies.ToArray())
            {
                var vector = enemy.Position - playerPosition;
                if (vector.magnitude > reach + enemy.VisualScale * .24f || Vector2.Dot(vector.normalized, direction) < .15f) continue;
                float damage = attack + feastStacks * 2f +
                    (unlocked.Contains("m_beak") ? 3 : 0) +
                    (reefStrike && enemy.Kind >= 9 ? 6 : 0);
                if (unlocked.Contains("v_hemorrhage") && enemy.BleedStacks > 0)
                    damage += enemy.BleedStacks * 4f;
                float dealt = Mathf.Max(1, damage - Mathf.Max(0, enemy.Armor - (unlocked.Contains("m_beak") ? 6 : 0)));
                enemy.Hp -= dealt;
                AddFloating(enemy.Position, Mathf.CeilToInt(dealt).ToString(), new Color(1f, .91f, .60f));
                enemy.Flash = .15f;
                enemy.AlertTime = 8f;
                enemy.Position += reefStrike && enemy.Kind >= 9 ? -vector.normalized * .65f :
                    vector.normalized * (unlocked.Contains("a_claw2") ? .65f : .25f);
                if (reefStrike && enemy == coastEncounterTarget && coastEncounterKind == 2 &&
                    coastEncounterStatus == 1)
                {
                    reefPulls++;
                    AddFloating(enemy.Position, "牵回 " + reefPulls + "/2", new Color(.98f, .79f, .51f));
                    if (reefPulls >= 2) CompleteCoastEncounter();
                }
                if (unlocked.Contains("a_claw2")) enemy.StaggerTime = .35f;
                if (unlocked.Contains("v_claw")) ApplyBleed(enemy);
                if (unlocked.Contains("v_fang")) ApplyPoison(enemy);
                hit = true;
                hasHit = true;
                Emit(enemy.Position, new Color(1f, .49f, .35f), 7);
                if (enemy.Hp <= 0) { Kill(enemy); if (screen != Screen.Playing) return; }
            }
            if (unlocked.Contains("h_pistol_shrimp") && shotClock <= 0)
            { FireShockwave(); shotClock = 1.2f; }
            if (hit)
            {
                shakeTime = Mathf.Max(shakeTime, .08f); shakePower = .17f;
                PlaySound(hitSound);
            }
            if (hit && firstHit) Notify("命中目标；消灭猎物后可自动进食");
        }

        private string BuildSkillName()
        {
            switch (selectedSkillStyle)
            {
                case "毒蚀": return "毒刺喷射";
                case "反伤": return "镜壳招架";
                case "流血": return "追猎突袭";
                case "墨雾": return "定点喷墨";
                case "吞噬": return "饥狂吞食";
                default: return "待形成构筑";
            }
        }

        private bool HasActiveSkill(string style)
        {
            switch (style)
            {
                case "毒蚀": return unlocked.Contains("v_fang");
                case "反伤": return unlocked.Contains("s_crystal");
                case "流血": return unlocked.Contains("v_claw");
                case "墨雾": return unlocked.Contains("m_ink");
                case "吞噬": return unlocked.Contains("s_gorge");
                default: return false;
            }
        }

        private void CycleBuildSkill()
        {
            string[] order = { "毒蚀", "反伤", "流血", "墨雾", "吞噬" };
            var available = order.Where(HasActiveSkill).ToArray();
            if (available.Length == 0) return;
            int index = Array.IndexOf(available, selectedSkillStyle);
            selectedSkillStyle = available[(index + 1) % available.Length];
            Notify("当前流派技：" + BuildSkillName() + "（Q 使用）", 2f);
        }

        private void UseBuildSkill()
        {
            if (selectedSkillStyle.Length == 0 || !HasActiveSkill(selectedSkillStyle)) return;
            string style = selectedSkillStyle;
            Color effect = palette;
            if (style == "毒蚀")
            {
                bool advanced = unlocked.Contains("v_toxin_bloom");
                int hits = 0;
                foreach (var enemy in enemies.ToArray())
                {
                    Vector2 delta = enemy.Position - playerPosition;
                    if (delta.magnitude > 4f + enemy.VisualScale * .2f ||
                        Vector2.Dot(delta.normalized, direction) < .65f) continue;
                    for (int i = 0; i < (advanced ? 3 : 2); i++) ApplyPoison(enemy);
                    enemy.Hp -= attack * .6f;
                    enemy.Flash = .2f;
                    hits++;
                    if (enemy.Hp <= 0) Kill(enemy);
                    if (screen != Screen.Playing) break;
                }
                effect = new Color(.45f, 1f, .43f);
                buildSkillClock = 6f;
                Notify("毒刺喷射：" + hits + " 个目标染毒", 2f);
            }
            else if (style == "反伤")
            {
                bool advanced = unlocked.Contains("s_reversal_spines");
                guardTime = advanced ? 2.2f : 1.45f;
                parryWindow = .48f;
                invulnerable = Mathf.Max(invulnerable, .15f);
                effect = new Color(.58f, .85f, 1f);
                buildSkillClock = advanced ? 7f : 8f;
                Notify("镜壳招架：前半秒精准招架，之后仍可减伤", 2f);
            }
            else if (style == "流血")
            {
                bool advanced = unlocked.Contains("v_hunt_instinct");
                Vector2 from = playerPosition;
                playerPosition += direction * (advanced ? 3.4f : 2.6f);
                playerPosition.x = Mathf.Clamp(playerPosition.x, -WorldHalfWidth + 1, WorldHalfWidth - 1);
                playerPosition.y = Mathf.Clamp(playerPosition.y, -WorldHalfHeight + 1, WorldHalfHeight - 1);
                playerObject.transform.position = playerPosition;
                invulnerable = Mathf.Max(invulnerable, .22f);
                foreach (var enemy in enemies.ToArray())
                {
                    Vector2 segment = playerPosition - from;
                    float projection = Mathf.Clamp01(Vector2.Dot(enemy.Position - from, segment) /
                        Mathf.Max(.01f, segment.sqrMagnitude));
                    if (Vector2.Distance(enemy.Position, from + segment * projection) > .65f + enemy.VisualScale * .28f) continue;
                    enemy.Hp -= Mathf.Max(1f, attack * (advanced ? 1.55f : 1.1f) - enemy.Armor);
                    ApplyBleed(enemy);
                    if (advanced) ApplyBleed(enemy);
                    enemy.Flash = .22f;
                    if (enemy.Hp <= 0) Kill(enemy);
                    if (screen != Screen.Playing) break;
                }
                effect = new Color(1f, .43f, .39f);
                buildSkillClock = 6.5f;
                Notify("追猎突袭：穿过猎物并撕开伤口", 2f);
            }
            else if (style == "墨雾")
            {
                CreateInkCloud(playerPosition + direction * 2f);
                effect = new Color(.72f, .49f, 1f);
                buildSkillClock = 7f;
            }
            else if (style == "吞噬")
            {
                bool advanced = unlocked.Contains("s_apex_appetite");
                var meat = pickups.Where(food => !food.Fruit &&
                    Vector2.Distance(food.Position, playerPosition) <= 2.1f)
                    .OrderBy(food => Vector2.Distance(food.Position, playerPosition)).FirstOrDefault();
                if (meat != null)
                {
                    for (int i = meat.BitesLeft; i > 0 && pickups.Contains(meat); i--) EatBite(meat);
                    hp = Mathf.Min(maxHp, hp + 6f);
                }
                else hp = Mathf.Max(1f, hp - (advanced ? 7f : 5f));
                feastStacks = Mathf.Min(advanced ? 5 : 3, feastStacks + 2);
                feastTime = advanced ? 8f : 5f;
                scent = Mathf.Min(100f, scent + (advanced ? 28f : 18f));
                effect = new Color(1f, .70f, .34f);
                buildSkillClock = 9f;
                Notify(meat == null ? "饥狂吞食：以生命换取盛宴" : "饥狂吞食：吞下附近猎物", 2f);
            }
            if (buildSkillClock > 0)
            {
                buildSkillUses++;
                playerAttackPose = .32f;
                Emit(playerPosition + direction * .8f, effect, 20);
                shakeTime = Mathf.Max(shakeTime, .11f); shakePower = .20f;
                PlaySound(skillSound);
            }
        }

        private void ApplyBleed(Enemy enemy)
        {
            enemy.BleedStacks = Mathf.Min(3, enemy.BleedStacks + 1);
            enemy.BleedTime = 3.5f;
        }

        private void ApplyPoison(Enemy enemy)
        {
            enemy.PoisonStacks = Mathf.Min(unlocked.Contains("v_toxin_bloom") ? 7 : unlocked.Contains("v_toxin_sac") ? 5 : 3,
                enemy.PoisonStacks + 1);
            enemy.PoisonTime = 5f;
        }

        private void UpdateEnemies(float dt)
        {
            foreach (var enemy in enemies.ToArray())
            {
                if (!enemies.Contains(enemy)) continue;
                enemy.AttackClock -= dt; enemy.TurnClock -= dt; enemy.Flash -= dt; enemy.AlertTime -= dt;
                enemy.StaggerTime -= dt; enemy.InkSlowTime -= dt;
                enemy.WakeClock -= dt; enemy.PulseClock -= dt;
                enemy.SpecialClock -= dt;
                enemy.AttackPose = Mathf.Max(0, enemy.AttackPose - dt);
                if (enemy.BleedTime > 0)
                {
                    enemy.BleedTime -= dt;
                    enemy.Hp -= enemy.BleedStacks * (enemy.Moving ? 3.5f : 2f) * dt;
                    if (enemy.BleedTime <= 0) enemy.BleedStacks = 0;
                }
                if (enemy.PoisonTime > 0)
                {
                    enemy.PoisonTime -= dt;
                    enemy.Hp -= enemy.PoisonStacks * 1.7f * dt;
                    if (enemy.PoisonTime <= 0) enemy.PoisonStacks = 0;
                }
                if (enemy.Hp <= 0) { Kill(enemy); if (screen != Screen.Playing) return; continue; }
                Vector2 oldPosition = enemy.Position;
                Vector2 delta = playerPosition - enemy.Position;
                float distance = delta.magnitude;
                bool playerDiving = diveTime > 0 && WaterDepthAt(playerPosition) > 0;
                if (enemy.Kind == 11 && !enemy.Boss)
                {
                    if (enemy.PulseWindup > 0)
                    {
                        enemy.PulseWindup -= dt;
                        if (enemy.PulseWindup <= 0)
                        {
                            enemy.AttackPose = .28f;
                            Emit(enemy.Position, new Color(.65f, .91f, 1f), 20);
                            if (WaterDepthAt(playerPosition) > 0 && distance < 2.25f && invulnerable <= 0)
                            {
                                hp -= 9f;
                                ShowPlayerDamage(9f);
                                invulnerable = .5f;
                                lastDamageSource = "电鳐放电";
                                Emit(playerPosition, new Color(.83f, .95f, 1f), 11);
                            }
                        }
                    }
                    else if (enemy.PulseClock <= 0 && WaterDepthAt(enemy.Position) > 0 &&
                        WaterDepthAt(playerPosition) > 0 && distance < 2.65f)
                    {
                        enemy.PulseWindup = .65f;
                        enemy.PulseClock = 4.8f;
                        Emit(enemy.Position, new Color(.89f, .96f, 1f), 10);
                        Notify("电鳐正在蓄电：离开水域，或冲刺穿过放电圈", 1.9f);
                    }
                }
                int role = enemy.Kind % 3;
                bool prey = !enemy.Boss && role != 2;
                Enemy preyTarget = null;
                Enemy threat = null;
                Pickup carrion = null;
                if (prey)
                    threat = enemies.Where(other => other != enemy && !other.Boss && other.Kind % 3 == 2 &&
                        Vector2.Distance(other.Position, enemy.Position) < 3.5f)
                        .OrderBy(other => Vector2.Distance(other.Position, enemy.Position)).FirstOrDefault();
                else if (!enemy.Boss)
                    preyTarget = enemies.Where(other => other != enemy && other != coastEncounterTarget &&
                        !other.Boss && other.Kind % 3 != 2 &&
                        Vector2.Distance(other.Position, enemy.Position) < 7f)
                        .OrderBy(other => Vector2.Distance(other.Position, enemy.Position)).FirstOrDefault();
                if (role == 1 && threat == null)
                    carrion = pickups.Where(food => !food.Fruit && Vector2.Distance(food.Position, enemy.Position) < 5f)
                        .OrderBy(food => Vector2.Distance(food.Position, enemy.Position)).FirstOrDefault();
                float aggro = 3f + scent * .055f;
                if (unlocked.Contains("m_color") && Input.GetAxisRaw("Horizontal") == 0 &&
                    Input.GetAxisRaw("Vertical") == 0) aggro *= .55f;
                bool normalMovement = enemy.StaggerTime <= 0;
                if (!enemy.Boss && (enemy.Kind == 2 || enemy.Kind == 5 || enemy.Kind == 8) &&
                    UpdateEnemySpecial(enemy, dt, distance, delta, playerDiving)) normalMovement = false;
                bool bossPulse = enemy.Boss && UpdateBossPulse(enemy, dt);
                if (bossPulse) normalMovement = false;
                if (enemy.Boss && enemy.Hp <= enemy.MaxHp * .5f && !enemy.BossSecondPhase)
                {
                    enemy.BossSecondPhase = true;
                    enemy.BossSkillClock = 1.4f;
                    Notify("顶级掠食者进入第二阶段：观察橙色突进预告", 4.5f);
                }
                if (enemy.Boss && enemy.BossSecondPhase && !bossPulse)
                {
                    if (enemy.BossWindup > 0)
                    {
                        enemy.BossWindup -= dt;
                        normalMovement = false;
                        if (enemy.Telegraph != null)
                        {
                            var line = enemy.Telegraph.GetComponent<LineRenderer>();
                            line.SetPosition(0, enemy.Position);
                            line.SetPosition(1, enemy.Position + enemy.ChargeDirection * 6);
                        }
                        if (enemy.BossWindup <= 0)
                        {
                            if (enemy.Telegraph != null) Destroy(enemy.Telegraph);
                            enemy.Telegraph = null;
                            enemy.BossCharge = .46f;
                        }
                    }
                    else if (enemy.BossCharge > 0)
                    {
                        enemy.BossCharge -= dt;
                        enemy.Position += enemy.ChargeDirection * 12f * dt;
                        normalMovement = false;
                    }
                    else
                    {
                        enemy.BossSkillClock -= dt;
                        if (enemy.BossSkillClock <= 0)
                        {
                            StartBossTelegraph(enemy, delta.normalized);
                            normalMovement = false;
                        }
                    }
                }
                if (normalMovement)
                {
                    Vector2 travel = Vector2.zero;
                    float movementFactor = 1f;
                    if (enemy.Boss) travel = delta;
                    else if (prey && threat != null) travel = enemy.Position - threat.Position;
                    else if (prey && !playerDiving && (distance < 4f || enemy.AlertTime > 0)) travel = -delta;
                    else if (role == 1 && carrion != null) travel = carrion.Position - enemy.Position;
                    else if (!prey && !playerDiving && (enemy.AlertTime > 0 || distance < aggro)) travel = delta;
                    else if (!prey && preyTarget != null) travel = preyTarget.Position - enemy.Position;
                    else
                    {
                        if (enemy.TurnClock <= 0)
                        {
                            enemy.Wander = UnityEngine.Random.insideUnitCircle.normalized;
                            enemy.TurnClock = UnityEngine.Random.Range(1.2f, 3f);
                        }
                        travel = enemy.Wander;
                        movementFactor = .32f;
                    }
                    int depth = WaterDepthAt(enemy.Position);
                    if (enemy == coastEncounterTarget && coastEncounterStatus == 1 &&
                        coastEncounterKind == 1 && depth < 2)
                        travel += Vector2.right * 1.4f;
                    if (!enemy.Boss && enemy.Kind == 9 && threat == null && distance >= 4f)
                    {
                        var school = enemies.Where(other => other != enemy && other.Kind == 9 &&
                            Vector2.Distance(other.Position, enemy.Position) < 3.5f).ToArray();
                        if (school.Length > 0)
                        {
                            Vector2 center = school.Aggregate(Vector2.zero, (sum, fish) => sum + fish.Position) / school.Length;
                            travel += (center - enemy.Position).normalized * .55f;
                        }
                    }
                    if (!enemy.Boss && (enemy.Kind == 9 || enemy.Kind == 11) && depth == 0)
                        travel.x = Mathf.Abs(travel.x) + .8f;
                    if (!enemy.Boss && enemy.Kind == 10 && depth == 2)
                        travel.x = -Mathf.Abs(travel.x) - .8f;
                    float habitatSpeed = enemy.Boss ? 1f : (enemy.Kind == 9 || enemy.Kind == 11) ?
                        depth == 0 ? .45f : 1.2f : enemy.Kind == 10 && depth == 2 ? .45f : 1f;
                    if (travel.sqrMagnitude > .01f && (enemy.Boss || prey || movementFactor < 1f || travel.magnitude > .55f))
                        enemy.Position += travel.normalized * enemy.Speed * movementFactor * habitatSpeed *
                            (enemy.InkSlowTime > 0 ? .42f : 1f) * dt;
                }
                enemy.Position.x = Mathf.Clamp(enemy.Position.x, -WorldHalfWidth + .5f, WorldHalfWidth - .5f);
                enemy.Position.y = Mathf.Clamp(enemy.Position.y, -WorldHalfHeight + .5f, WorldHalfHeight - .5f);
                if (enemy == coastEncounterTarget && coastEncounterStatus == 1 && coastEncounterKind == 2)
                    enemy.Position.x = Mathf.Min(enemy.Position.x, CoastlineAt(enemy.Position.y) + 6.7f);
                enemy.Object.transform.position = enemy.Position;
                if (!enemy.Boss && (enemy.Kind == 9 || enemy.Kind == 11) && WaterDepthAt(enemy.Position) > 0 &&
                    enemy.WakeClock <= 0 && distance < 8f)
                {
                    Emit(enemy.Position, new Color(.67f, .91f, 1f, .6f), 2);
                    enemy.WakeClock = .7f;
                }
                float baseScale = enemy.VisualScale;
                float pulse = 1f + Mathf.Sin(Time.time * (enemy.Boss ? 2.1f : 3.4f) + enemy.Kind) * .025f;
                enemy.Object.transform.localScale = Vector3.one * baseScale * pulse;
                var renderer = enemy.Object.GetComponent<SpriteRenderer>();
                bool moving = (enemy.Position - oldPosition).sqrMagnitude > .000025f;
                enemy.Moving = moving;
                enemy.AnimationClock += dt * (moving ? enemy.Kind == 9 ? 11f : 8f : 1.4f);
                int frame = enemy.AttackPose > 0 || enemy.PulseWindup > 0 || enemy.BossWindup > 0 ? 4 :
                    moving ? Mathf.FloorToInt(enemy.AnimationClock) % 4 :
                    Mathf.FloorToInt(enemy.AnimationClock) % 2 * 2;
                renderer.sprite = enemy.Boss ? bossFrames[frame] : enemyFrames[enemy.Kind][frame];
                if (!enemy.Boss && Mathf.Abs(enemy.Position.x - oldPosition.x) > .005f)
                    renderer.flipX = enemy.Position.x < oldPosition.x;
                renderer.color = enemy.Flash > 0 ? new Color(1f, .66f, .66f) :
                    enemy == coastEncounterTarget && coastEncounterStatus == 1 ?
                        (coastEncounterKind == 1 ? new Color(.58f, .94f, 1f) : new Color(1f, .76f, .46f)) :
                    enemy.PulseWindup > 0 ? new Color(.62f, .92f, 1f) :
                    enemy.SpecialWindup > 0 ? (enemy.Kind == 8 ? new Color(.57f, .84f, 1f) :
                        new Color(1f, .67f, .36f)) :
                    enemy.BossPulseWindup > 0 ? new Color(.52f, .89f, 1f) :
                    enemy.BossWindup > 0 ? new Color(1f, .62f, .25f) :
                    enemy.BleedTime > 0 ? new Color(1f, .70f, .66f) :
                    enemy.PoisonTime > 0 ? new Color(.65f, 1f, .60f) :
                    enemy.InkSlowTime > 0 ? new Color(.72f, .63f, 1f) :
                    role == 0 ? Color.white : role == 1 ? new Color(1f, .98f, .94f) : new Color(1f, .95f, .93f);
                distance = Vector2.Distance(playerPosition, enemy.Position);
                if (role == 1 && carrion != null && enemies.Contains(enemy) &&
                    Vector2.Distance(enemy.Position, carrion.Position) < .68f && enemy.AttackClock <= 0 && pickups.Contains(carrion))
                {
                    carrion.BitesLeft--;
                    enemy.Hp = Mathf.Min(enemy.MaxHp, enemy.Hp + 3f);
                    enemy.AttackClock = .8f;
                    enemy.AttackPose = .18f;
                    if (carrion.BitesLeft <= 0) { pickups.Remove(carrion); Destroy(carrion.Object); }
                }
                if (!prey && preyTarget != null && enemy.AlertTime <= 0 && distance >= aggro &&
                    Vector2.Distance(enemy.Position, preyTarget.Position) < .43f + enemy.VisualScale * .34f && enemy.AttackClock <= 0)
                {
                    preyTarget.Hp -= enemy.Damage;
                    preyTarget.Flash = .15f;
                    enemy.AttackClock = 1.1f;
                    enemy.AttackPose = .22f;
                    Emit(preyTarget.Position, new Color(1f, .54f, .40f), 5);
                    if (preyTarget.Hp <= 0) Kill(preyTarget, false);
                }
                if (!prey && distance < .43f + enemy.VisualScale * .36f && enemy.AttackClock <= 0 &&
                    enemy.StaggerTime <= 0 && enemy.BossWindup <= 0 && enemy.BossPulseWindup <= 0 &&
                    invulnerable <= 0)
                {
                    float damage = Mathf.Max(1, enemy.Damage - defense * .42f);
                    bool perfectParry = parryWindow > 0 && guardTime > 0;
                    if (perfectParry) damage *= .15f;
                    else if (guardTime > 0) damage *= .4f;
                    float blocked = Mathf.Max(0, enemy.Damage - damage);
                    hp -= damage;
                    ShowPlayerDamage(damage);
                    lastDamageSource = enemy.Boss ? "顶级掠食者" : CrabData.CreatureNames[enemy.Kind];
                    enemy.AttackClock = enemy.Boss ? .75f : 1.1f;
                    enemy.AttackPose = .26f;
                    invulnerable = .55f;
                    playerRenderer.color = new Color(1f, .7f, .7f);
                    Emit(playerPosition, new Color(1f, .4f, .37f), 9);
                    if (unlocked.Contains("s_crystal"))
                    {
                        float reflected = 4f + blocked * .55f;
                        if (perfectParry)
                        {
                            reflected += 12f;
                            parryWindow = 0;
                            enemy.StaggerTime = Mathf.Max(enemy.StaggerTime, .8f);
                            AddFloating(enemy.Position, "精准招架", new Color(.67f, .92f, 1f));
                            Emit(enemy.Position, new Color(.64f, .88f, 1f), 12);
                        }
                        if (unlocked.Contains("s_mirror_shell"))
                        {
                            reflected += 5f + blocked * .7f + (guardTime > 0 ? 6f : 0f);
                            if (unlocked.Contains("s_reversal_spines")) reflected += 8f + blocked * .25f;
                            enemy.StaggerTime = Mathf.Max(enemy.StaggerTime, .35f);
                        }
                        enemy.Hp -= reflected;
                        Emit(enemy.Position, new Color(.73f, .83f, 1f), 7);
                    }
                    if (enemy.Hp <= 0) { Kill(enemy); if (screen != Screen.Playing) return; }
                }
            }
            if (invulnerable <= 0 && guardTime <= 0 && playerRenderer != null) playerRenderer.color = Color.white;
        }

        private bool UpdateEnemySpecial(Enemy enemy, float dt, float distance, Vector2 delta, bool playerDiving)
        {
            if (enemy.SpecialWindup > 0)
            {
                if (enemy.StaggerTime > 0)
                {
                    enemy.SpecialWindup = 0;
                    enemy.SpecialClock = 2f;
                    if (enemy.SpecialTelegraph != null) Destroy(enemy.SpecialTelegraph);
                    enemy.SpecialTelegraph = null;
                    return false;
                }
                enemy.SpecialWindup -= dt;
                if (enemy.SpecialWindup > 0) return true;
                if (enemy.SpecialTelegraph != null) Destroy(enemy.SpecialTelegraph);
                enemy.SpecialTelegraph = null;
                enemy.AttackPose = .28f;
                enemy.AttackClock = 1.2f;
                if (enemy.Kind == 2)
                {
                    Vector2 pounceStart = enemy.Position;
                    enemy.Position += enemy.SpecialDirection * 2.4f;
                    Emit(enemy.Position, new Color(.78f, 1f, .49f), 13);
                    Vector2 pounce = enemy.Position - pounceStart;
                    float along = Mathf.Clamp01(Vector2.Dot(playerPosition - pounceStart, pounce) /
                        Mathf.Max(.01f, pounce.sqrMagnitude));
                    if (Vector2.Distance(playerPosition, pounceStart + pounce * along) < 1.15f)
                        ApplyEnemySpecialHit(enemy, 8f, "藤钳蟹扑击");
                }
                else if (enemy.Kind == 5)
                {
                    Emit(enemy.Position + enemy.SpecialDirection * 1.8f, new Color(1f, .70f, .32f), 15);
                    Vector2 toPlayer = playerPosition - enemy.Position;
                    if (toPlayer.magnitude < 4f && Vector2.Dot(toPlayer.normalized, enemy.SpecialDirection) > .85f &&
                        ApplyEnemySpecialHit(enemy, 6f, "荒棘蝎尾刺"))
                        playerVenomTime = Mathf.Max(playerVenomTime, 3.5f);
                }
                else
                {
                    Emit(enemy.Position, new Color(.58f, .85f, 1f), 19);
                    if (Vector2.Distance(enemy.Position, playerPosition) < 2.5f &&
                        ApplyEnemySpecialHit(enemy, 5f, "霜牙兽寒潮"))
                        playerChillTime = Mathf.Max(playerChillTime, 2.8f);
                }
                return true;
            }
            float range = enemy.Kind == 2 ? 2.7f : enemy.Kind == 5 ? 3.8f : 3.2f;
            if (enemy.SpecialClock > 0 || enemy.StaggerTime > 0 || playerDiving || distance > range) return false;
            enemy.SpecialDirection = delta.sqrMagnitude < .01f ? Vector2.right : delta.normalized;
            enemy.SpecialWindup = enemy.Kind == 2 ? .65f : enemy.Kind == 5 ? .85f : 1f;
            enemy.SpecialClock = enemy.Kind == 2 ? 5f : enemy.Kind == 5 ? 6.5f : 7f;
            bool frost = enemy.Kind == 8;
            GameObject warning;
            if (frost)
            {
                warning = MakeSpriteObject("Frost warning", sprites["shock"], enemy.Position, 6, 5f);
                warning.GetComponent<SpriteRenderer>().color = new Color(.45f, .83f, 1f, .55f);
            }
            else
            {
                warning = new GameObject("Predator warning");
                var line = warning.AddComponent<LineRenderer>();
                line.material = new Material(Shader.Find("Sprites/Default"));
                line.positionCount = 3;
                line.loop = true;
                line.startWidth = .10f; line.endWidth = .10f;
                line.startColor = new Color(1f, .72f, .35f, .95f);
                line.endColor = new Color(1f, .49f, .24f, .95f);
                line.sortingOrder = 6;
                float reach = enemy.Kind == 5 ? 4f : 2.4f;
                float halfWidth = enemy.Kind == 5 ? 2.4f : 1.15f;
                Vector2 side = new Vector2(-enemy.SpecialDirection.y, enemy.SpecialDirection.x) * halfWidth;
                line.SetPosition(0, enemy.Position + enemy.SpecialDirection * reach + side);
                line.SetPosition(1, enemy.Position);
                line.SetPosition(2, enemy.Position + enemy.SpecialDirection * reach - side);
            }
            enemy.SpecialTelegraph = warning;
            Notify(enemy.Kind == 2 ? "藤钳蟹正要扑击：横向闪避或打断它" :
                enemy.Kind == 5 ? "荒棘蝎抬尾：离开橙色刺击方向" :
                "霜牙兽蓄起寒潮：退出蓝色范围", 2f);
            return true;
        }

        private bool ApplyEnemySpecialHit(Enemy enemy, float rawDamage, string source)
        {
            if (invulnerable > 0) return false;
            float damage = Mathf.Max(1f, rawDamage - defense * .42f);
            if (guardTime > 0) damage *= .4f;
            hp -= damage;
            ShowPlayerDamage(damage);
            invulnerable = .55f;
            lastDamageSource = source;
            playerRenderer.color = new Color(1f, .66f, .59f);
            Emit(playerPosition, enemy.Boss || enemy.Kind == 8 ? new Color(.65f, .88f, 1f) :
                new Color(1f, .49f, .35f), 10);
            return true;
        }

        private bool UpdateBossPulse(Enemy enemy, float dt)
        {
            if (enemy.BossPulseWindup > 0)
            {
                if (enemy.StaggerTime > 0)
                {
                    enemy.BossPulseWindup = 0;
                    enemy.BossPulseClock = 3f;
                    if (enemy.PulseTelegraph != null) Destroy(enemy.PulseTelegraph);
                    enemy.PulseTelegraph = null;
                    Notify("潮息被打断", 1.5f);
                    return false;
                }
                enemy.BossPulseWindup -= dt;
                if (enemy.PulseTelegraph != null)
                    enemy.PulseTelegraph.transform.position = enemy.Position;
                if (enemy.BossPulseWindup > 0) return true;
                if (enemy.PulseTelegraph != null) Destroy(enemy.PulseTelegraph);
                enemy.PulseTelegraph = null;
                float range = enemy.BossSecondPhase ? 3.25f : 2.7f;
                Emit(enemy.Position, new Color(.49f, .86f, 1f), 25);
                PlaySound(skillSound);
                if (Vector2.Distance(enemy.Position, playerPosition) < range && diveTime <= 0)
                {
                    if (ApplyEnemySpecialHit(enemy, 8f, "潮汐巨兽的潮息"))
                    {
                        bossPulseHits++;
                        playerChillTime = Mathf.Max(playerChillTime, 1.5f);
                    }
                }
                else bossPulseDodges++;
                enemy.AttackPose = .32f;
                return true;
            }
            enemy.BossPulseClock -= dt;
            if (enemy.BossPulseClock > 0 || enemy.StaggerTime > 0 ||
                enemy.BossWindup > 0 || enemy.BossCharge > 0 ||
                Vector2.Distance(enemy.Position, playerPosition) > 4f) return false;
            enemy.BossPulseWindup = .9f;
            enemy.BossPulseClock = enemy.BossSecondPhase ? 5.5f : 8f;
            float radius = enemy.BossSecondPhase ? 3.25f : 2.7f;
            enemy.PulseTelegraph = new GameObject("Boss tide breath warning");
            enemy.PulseTelegraph.transform.position = enemy.Position;
            var ring = enemy.PulseTelegraph.AddComponent<LineRenderer>();
            ring.material = new Material(Shader.Find("Sprites/Default"));
            ring.useWorldSpace = false;
            ring.positionCount = 49;
            ring.loop = false;
            ring.startWidth = .12f; ring.endWidth = .12f;
            ring.startColor = new Color(.46f, .89f, 1f, .92f);
            ring.endColor = ring.startColor;
            ring.sortingOrder = 6;
            for (int i = 0; i <= 48; i++)
            {
                float angle = i * Mathf.PI * 2f / 48f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius, 0));
            }
            Notify("潮汐巨兽蓄起潮息：离开蓝色范围，或打断它", 2f);
            return true;
        }

        private void StartBossTelegraph(Enemy enemy, Vector2 aim)
        {
            enemy.ChargeDirection = aim.sqrMagnitude < .01f ? Vector2.right : aim.normalized;
            enemy.BossWindup = .8f;
            enemy.BossSkillClock = 3.5f;
            var obj = new GameObject("Boss charge warning");
            var line = obj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.positionCount = 2;
            line.startWidth = .16f; line.endWidth = .16f;
            line.startColor = new Color(1f, .67f, .20f, .9f);
            line.endColor = new Color(1f, .33f, .12f, .5f);
            line.sortingOrder = 7;
            line.SetPosition(0, enemy.Position);
            line.SetPosition(1, enemy.Position + enemy.ChargeDirection * 6);
            enemy.Telegraph = obj;
        }

        private void Kill(Enemy enemy, bool playerKill = true)
        {
            if (enemy == coastEncounterTarget)
            {
                if (playerKill && (coastEncounterKind == 1 || reefPulls >= 2)) CompleteCoastEncounter();
                else { coastEncounterStatus = 3; coastEncounterTarget = null;
                    Notify(playerKill ? "试炼鱼被击杀，却没有被牵回浅滩" :
                        "试炼鱼被其他掠食者抢走了", 3f); }
            }
            enemies.Remove(enemy);
            if (enemy == boss) boss = null;
            if (enemy.SpecialTelegraph != null) Destroy(enemy.SpecialTelegraph);
            if (enemy.PulseTelegraph != null) Destroy(enemy.PulseTelegraph);
            if (!enemy.Boss && enemy.PoisonStacks > 0 && unlocked.Contains("v_toxin_sac"))
            {
                foreach (var nearby in enemies.Where(other => other.Hp > 0 &&
                    Vector2.Distance(other.Position, enemy.Position) <
                    (unlocked.Contains("v_toxin_bloom") ? 3.2f : 2.1f)))
                    ApplyPoison(nearby);
                Emit(enemy.Position, new Color(.47f, .94f, .40f), 13);
            }
            if (enemy.Telegraph != null) Destroy(enemy.Telegraph);
            Emit(enemy.Position, enemy.Boss ? new Color(1f, .7f, .18f) : new Color(1f, .55f, .4f), enemy.Boss ? 28 : 10);
            Destroy(enemy.Object);
            if (enemy.Boss) { Gain(120, 8); EndRun(true); return; }
            if (playerKill) kills++;
            SpawnPickup(enemy.Position, false, enemy.Kind);
        }

        private void UpdatePickups(float dt)
        {
            foreach (var pickup in pickups.ToArray())
            {
                pickup.Life -= dt;
                float distance = Vector2.Distance(pickup.Position, playerPosition);
                float magnet = unlocked.Contains("m_bigeye") ? 3.5f : unlocked.Contains("a_eye") ? 2.6f : 0f;
                if (distance < magnet && distance > .1f)
                {
                    pickup.Position = Vector2.MoveTowards(pickup.Position, playerPosition, 4.5f * dt);
                    distance = Vector2.Distance(pickup.Position, playerPosition);
                }
                float foodScale = .56f * (pickup.Fruit ? pickup.BitesLeft / 2f : pickup.BitesLeft / 3f);
                pickup.Object.transform.localScale = Vector3.one * foodScale *
                    (1f + Mathf.Sin(Time.time * 4f + pickup.Position.x) * .045f);
                pickup.Object.transform.position = pickup.Position + Vector2.up *
                    (Mathf.Sin(Time.time * 3f + pickup.Position.x) * .07f);
                if (distance < .78f)
                {
                    pickup.BiteClock -= dt;
                    if (pickup.BiteClock <= 0) EatBite(pickup);
                }
                else if (pickup.Life <= 0) { pickups.Remove(pickup); Destroy(pickup.Object); }
            }
        }

        private void EatBite(Pickup pickup)
        {
            pickup.BitesLeft--;
            bool finished = pickup.BitesLeft <= 0;
            if (finished)
                foodAffinity[pickup.Fruit ? 4 : Mathf.Clamp(pickup.OriginKind / 3, 0, 3)]++;
            scent = Mathf.Clamp(scent + (pickup.Fruit ? -8f : 6f + crab * .6f), 0, 100);
            Gain(pickup.Fruit ? 5 : finished ? 9 : 8, finished ? pickup.Fruit ? 1 : 2 : 0);
            if (!pickup.Fruit) hp = Mathf.Min(maxHp, hp + (unlocked.Contains("s_absorb") ? 4f : 2f));
            if (!pickup.Fruit && unlocked.Contains("s_gorge"))
            {
                feastStacks = Mathf.Min(unlocked.Contains("s_apex_appetite") ? 5 : 3, feastStacks + 1);
                feastTime = unlocked.Contains("s_apex_appetite") ? 8f : 5f;
            }
            Emit(pickup.Position, pickup.Fruit ? new Color(.78f, 1f, .55f) : new Color(1f, .66f, .51f), 3);
            if (finished)
            {
                if (!pickup.Fruit) consumed++;
                pickups.Remove(pickup); Destroy(pickup.Object);
                if (!pickup.Fruit) Notify("已吃完猎物  ·  生命与进化资源增加");
            }
            else pickup.BiteClock = unlocked.Contains("m_sucker") ? .26f : .48f;
        }

        private void Gain(int experience, int points)
        {
            hasResource = true;
            xp += experience; totalExperience += experience; evoPoints += points;
            while (xp >= xpTarget)
            {
                xp -= xpTarget; level++; maxHp += 4; hp = Mathf.Min(maxHp, hp + 12);
                attack += 1; evoPoints += 2; xpTarget = 55 + level * 18;
                pendingChoices++;
            }
            if (pendingChoices > 0 && screen == Screen.Playing) OpenNextChoice();
        }

        private void OpenNextChoice()
        {
            var pool = CrabData.Nodes.Where(CanUnlock).ToList();
            if (pool.Count == 0)
            {
                pendingChoices = 0;
                offers.Clear(); screen = Screen.Playing;
                maxHp += 8; hp = Mathf.Min(maxHp, hp + 8); attack += 2;
                Notify("进化谱系已满：获得基础体能");
                return;
            }
            if (!coastChoiceTaken)
            {
                var fin = pool.FirstOrDefault(node => node.Id == "m_tidefin");
                var claw = pool.FirstOrDefault(node => node.Id == "a_reefclaw");
                if (fin != null && claw != null)
                {
                    offers.Clear();
                    offers.Add(fin);
                    offers.Add(claw);
                    var other = pool.Where(node => node != fin && node != claw).ToArray();
                    if (!coastChoiceRequired && other.Length > 0)
                        offers.Add(other[UnityEngine.Random.Range(0, other.Length)]);
                }
                else RollOffers(pool);
            }
            else RollOffers(pool);
            screen = Screen.Choice;
        }

        private void RollOffers(List<EvolutionNode> pool = null)
        {
            if (pool == null) pool = CrabData.Nodes.Where(CanUnlock).ToList();
            offers.Clear();
            string currentStyle = CurrentBuildStyle();
            if (currentStyle != "未成型")
            {
                var continuation = pool.Where(node => BuildStyle(node.Id) == currentStyle).ToList();
                if (continuation.Count > 0)
                {
                    var selected = DrawWeighted(continuation);
                    offers.Add(selected);
                    pool.Remove(selected);
                }
            }
            while (offers.Count < 3 && pool.Count > 0)
            {
                var selected = DrawWeighted(pool);
                offers.Add(selected); pool.Remove(selected);
            }
        }

        private EvolutionNode DrawWeighted(List<EvolutionNode> pool)
        {
            float total = pool.Sum(node => OfferWeight(node));
            float roll = UnityEngine.Random.value * total;
            foreach (var node in pool)
            {
                roll -= OfferWeight(node);
                if (roll <= 0) return node;
            }
            return pool[pool.Count - 1];
        }

        private float OfferWeight(EvolutionNode node)
        {
            float weight = 1f + Mathf.Min(2.2f, AffinityForBranch(node.Branch) * .22f);
            string style = BuildStyle(node.Id);
            if (style.Length > 0 && unlocked.Any(id => BuildStyle(id) == style)) weight *= 2.2f;
            return weight;
        }

        private int AffinityForBranch(string branch)
        {
            switch (branch)
            {
                case "vertebrate": return foodAffinity[0];
                case "arthropod": return foodAffinity[1];
                case "mollusk": return foodAffinity[3];
                case "special": return foodAffinity[2] + foodAffinity[4];
                default: return 0;
            }
        }

        private static string BuildStyle(string id)
        {
            switch (id)
            {
                case "v_fang": case "v_toxin_sac": case "v_toxin_bloom": return "毒蚀";
                case "s_crystal": case "s_mirror_shell": case "s_reversal_spines": return "反伤";
                case "v_claw": case "v_hemorrhage": case "v_hunt_instinct": return "流血";
                case "m_tent": case "m_ink": case "m_smoke_grasp": case "m_color": case "m_blacktide": return "墨雾";
                case "s_absorb": case "s_gorge": case "s_fungus": case "m_sucker": case "s_apex_appetite": return "吞噬";
                default: return "";
            }
        }

        private string CurrentBuildStyle()
        {
            var styles = unlockHistory.Select(BuildStyle).Where(style => style.Length > 0).ToArray();
            if (styles.Length == 0) return "未成型";
            return styles.GroupBy(style => style).OrderByDescending(group => group.Count())
                .ThenByDescending(group => Array.LastIndexOf(styles, group.Key)).First().Key;
        }

        private static string SignedStat(int value) => value >= 0 ? "+" + value : value.ToString();

        private void RerollChoice()
        {
            if (!coastChoiceTaken && offers.Any(node => node.Id == "m_tidefin") &&
                offers.Any(node => node.Id == "a_reefclaw")) return;
            if (evoPoints < 3 || CrabData.Nodes.Count(CanUnlock) <= offers.Count) return;
            var previous = new HashSet<string>(offers.Select(node => node.Id));
            evoPoints -= 3;
            RollOffers();
            if (offers.All(node => previous.Contains(node.Id)))
            {
                var fresh = CrabData.Nodes.First(node => CanUnlock(node) && !previous.Contains(node.Id));
                offers[UnityEngine.Random.Range(0, offers.Count)] = fresh;
            }
        }

        private void ChooseEvolution(EvolutionNode node)
        {
            if (!offers.Contains(node) || !CanUnlock(node)) return;
            Unlock(node);
            if (firstChoiceSecond < 0) firstChoiceSecond = Mathf.RoundToInt(elapsed);
            choicesByMinute[Mathf.Clamp(Mathf.FloorToInt(elapsed / 60f), 0, choicesByMinute.Length - 1)]++;
            pendingChoices--;
            if (pendingChoices > 0) OpenNextChoice();
            else { offers.Clear(); screen = Screen.Playing; }
            if (node.Id == "m_tidefin" || node.Id == "a_reefclaw") StartCoastEncounter(node.Id == "m_tidefin");
        }

        private void StartCoastEncounter(bool tidefin)
        {
            if (coastEncounterStatus != 0 && coastEncounterStatus != 4) return;
            coastEncounterKind = tidefin ? 1 : 2;
            if (BiomeAt(playerPosition) != 3)
            {
                coastEncounterStatus = 4;
                Notify("回到海岸后，新的身体才能接受潮线试炼", 4f);
                return;
            }
            coastEncounterStatus = 1;
            coastEncounterDeadline = elapsed + 40f;
            float targetY = Mathf.Clamp(playerPosition.y - 3f, -WorldHalfHeight + 2f, WorldHalfHeight - 2f);
            float shore = CoastlineAt(targetY);
            Vector2 point = new Vector2(shore + (tidefin ? 6.2f : 3.4f), targetY);
            SpawnEnemy(point, false, 9);
            coastEncounterTarget = enemies[enemies.Count - 1];
            coastEncounterTarget.Hp = coastEncounterTarget.MaxHp = tidefin ? 52f : 105f;
            coastEncounterTarget.Speed = tidefin ? 1.65f : 1.15f;
            coastEncounterTarget.Wander = tidefin ? Vector2.right : Vector2.up;
            coastEncounterTarget.TurnClock = 40f;
            coastEncounterTarget.Flash = .3f;
            Notify(tidefin ? "潮鳍试炼：追上标记鱼，它会逃入深水" :
                "礁钳试炼：站在浅水中，钳击标记鱼两次并牵回", 5f);
        }

        private void UpdateCoastEncounter()
        {
            if (coastEncounterStatus == 4)
            {
                if (BiomeAt(playerPosition) == 3 && elapsed < 90f)
                    StartCoastEncounter(coastEncounterKind == 1);
                else if (elapsed >= 90f) coastEncounterStatus = 3;
                return;
            }
            if (coastEncounterStatus != 1) return;
            if (elapsed < coastEncounterDeadline && coastEncounterTarget != null) return;
            coastEncounterStatus = 3;
            coastEncounterTarget = null;
            Notify("潮线试炼结束；继续沿自己的路线生存", 3f);
        }

        private void CompleteCoastEncounter()
        {
            if (coastEncounterStatus != 1) return;
            coastEncounterStatus = 2;
            coastEncounterTarget = null;
            Emit(playerPosition, palette, 22);
            Notify(coastEncounterKind == 1 ? "追上深水鱼群：获得进化资源" :
                "从浅水牵回猎物：获得进化资源", 4f);
            Gain(24, 2);
        }

        private void Spawn(float dt)
        {
            spawnClock -= dt; fruitClock -= dt;
            if (fruitClock <= 0)
            {
                fruitClock = 5.5f;
                if (pickups.Count(p => p.Fruit) < 12) SpawnPickup(RandomNearPlayer(4, 9), true);
            }
            if (spawnClock > 0 || enemies.Count >= 27 || boss != null && enemies.Count >= 17) return;
            spawnClock = Mathf.Max(.75f, 2.5f - elapsed / 220f);
            SpawnEnemy(RandomNearPlayer(6, 10), false);
        }

        private void UpdateEcologyEvent(float dt)
        {
            ecologyEventTime = Mathf.Max(0, ecologyEventTime - dt);
            if (boss != null || nextEcologyEvent > 245f) return;
            if (!ecologyEventWarned && elapsed >= nextEcologyEvent - 10f)
            {
                ecologyEventWarned = true;
                Notify("生态异动将至：附近生物与食物会重新聚集", 3.5f);
            }
            if (elapsed < nextEcologyEvent) return;
            if (nextEcologyEvent < 70f && BiomeAt(playerPosition) == 3 && coastDecision == 0)
            {
                screen = Screen.EcologyChoice;
                Notify("搁浅鱼群：决定它们的去向", 4f);
            }
            else TriggerEcologyEvent(BiomeAt(playerPosition));
            nextEcologyEvent += 90f;
            ecologyEventWarned = false;
        }

        private void ResolveCoastDecision(bool eat)
        {
            if (screen != Screen.EcologyChoice) return;
            screen = Screen.Playing;
            coastDecision = eat ? 1 : 2;
            ecologyEventsTriggered++;
            ecologyEventTime = 12f;
            if (eat)
            {
                ecologyEventName = "吞食搁浅鱼 · 电鳐循味而来";
                scent = Mathf.Min(100f, scent + 40f);
                SpawnEnemy(RandomWaterNearPlayer(), false, 11);
                var ray = enemies[enemies.Count - 1];
                ray.AlertTime = 14f;
                ray.SpecialClock = 1.5f;
                Gain(30, 2);
                Notify("鱼肉带来进化，气味也引来了电鳐", 4.5f);
            }
            else
            {
                ecologyEventName = "放生搁浅鱼 · 等待回潮";
                scent = Mathf.Max(0, scent - 25f);
                hp = Mathf.Min(maxHp, hp + 12f);
                Notify("鱼群回到水里；若再来海岸，也许会遇见它们", 4.5f);
            }
            Emit(playerPosition, eat ? new Color(1f, .65f, .39f) : new Color(.55f, .90f, 1f), 20);
            Debug.Log("[CrabEvent] coast-decision=" + (eat ? "eat" : "release") +
                " time=" + Mathf.RoundToInt(elapsed));
        }

        private void UpdateReturnSchool()
        {
            if (coastDecision != 2 || returnSchoolSeen || elapsed < 110f ||
                BiomeAt(playerPosition) != 3 || boss != null) return;
            returnSchoolSeen = true;
            for (int i = 0; i < 3; i++) SpawnEnemy(RandomWaterNearPlayer(), false, 9);
            for (int i = 0; i < 2; i++) SpawnPickup(RandomWaterNearPlayer(), true);
            ecologyEventName = "回潮鱼群 · 归来的食物";
            ecologyEventTime = 12f;
            Notify("放生的鱼群回来了；它们带来两份海藻", 4f);
            Debug.Log("[CrabEvent] returned-school time=" + Mathf.RoundToInt(elapsed));
        }

        private void TriggerEcologyEvent(int biome)
        {
            Vector2 center = playerPosition;
            switch (biome)
            {
                case 0:
                    ecologyEventName = "雨林落果 · 食物涌现";
                    for (int i = 0; i < 4; i++)
                        SpawnPickup(center + UnityEngine.Random.insideUnitCircle.normalized *
                            UnityEngine.Random.Range(2f, 4.2f), true);
                    break;
                case 1:
                    ecologyEventName = "荒漠争食 · 尾刺逼近";
                    for (int i = 0; i < 2; i++)
                        SpawnPickup(center + UnityEngine.Random.insideUnitCircle.normalized * (2f + i), false, 4);
                    SpawnEnemy(RandomNearPlayer(4f, 5f), false, 5);
                    break;
                case 2:
                    ecologyEventName = "冰原裂隙 · 受困猎物";
                    SpawnEnemy(RandomNearPlayer(4f, 5f), false, 8);
                    var stranded = enemies[enemies.Count - 1];
                    stranded.Hp *= .45f;
                    stranded.StaggerTime = 3f;
                    SpawnPickup(center + Vector2.up * 2f, true);
                    break;
                default:
                    ecologyEventName = "海岸鱼群 · 追猎窗口";
                    for (int i = 0; i < 3; i++)
                        SpawnEnemy(RandomWaterNearPlayer(), false, 9);
                    break;
            }
            ecologyEventTime = 12f;
            ecologyEventsTriggered++;
            Notify(ecologyEventName, 4f);
            Emit(center, new Color(.67f, .91f, 1f), 18);
            Debug.Log("[CrabEvent] time=" + Mathf.RoundToInt(elapsed) + " biome=" +
                CrabData.Biomes[biome] + " event=" + ecologyEventName);
        }

        private void SpawnEnemy(Vector2 position, bool isBoss, int forcedKind = -1)
        {
            int biome = BiomeAt(position);
            float roll = UnityEngine.Random.value;
            int kind = forcedKind >= 0 ? forcedKind : biome == 3 ?
                WaterDepthAt(position) == 0 ? (roll < .18f ? 9 : roll < .86f ? 10 : 11) :
                WaterDepthAt(position) == 1 ? (roll < .52f ? 9 : roll < .79f ? 10 : 11) :
                (roll < .64f ? 9 : 11) :
                biome * 3 + (roll < .46f ? 0 : roll < .69f ? 1 : 2);
            int role = kind % 3;
            bool armored = !isBoss && role == 2;
            float scale = isBoss ? BossVisualSize : EnemyVisualSizes[kind];
            var objectName = isBoss ? "潮汐巨兽" : CrabData.CreatureNames[kind];
            var obj = MakeSpriteObject(objectName, sprites[isBoss ? "boss" : "enemy" + kind], position, 4, scale);
            float toughness = 1 + Mathf.Min(1.8f, elapsed / 350f);
            var enemy = new Enemy {
                Object = obj, Position = position, Kind = kind, Boss = isBoss, VisualScale = scale,
                MaxHp = isBoss ? 360 : (armored ? 46 + kind * 3 : role == 1 ? 27 + kind * 2 : 20 + kind * 2) * toughness,
                Speed = isBoss ? 2.5f : armored ? UnityEngine.Random.Range(2f, 2.25f) : role == 1 ? 1.55f : UnityEngine.Random.Range(1.3f, 1.65f),
                Damage = isBoss ? 19 : armored ? 9 + kind * .6f : 5 + kind * .5f,
                Armor = isBoss ? 4 : armored ? 3 + kind * .5f : 0,
                AttackClock = 1.2f, TurnClock = 0, BossSkillClock = 2.5f,
                BossPulseClock = 6f,
                SpecialClock = UnityEngine.Random.Range(2.2f, 3.4f)
            };
            enemy.Hp = enemy.MaxHp;
            enemies.Add(enemy);
            if (isBoss) boss = enemy;
        }

        private void SpawnBoss()
        {
            bossSpawned = true;
            SpawnEnemy(RandomNearPlayer(7, 8), true);
            bossSurvival = 0;
            Notify("顶级掠食者出现。击败它，或坚持 75 秒。", 6);
        }

        private void SpawnPickup(Vector2 position, bool fruit, int originKind = -1)
        {
            var obj = MakeSpriteObject(fruit ? "Fruit" : "Meat", sprites[fruit ? "fruit" : "meat"], position, 3, .56f);
            int source = fruit ? -1 : originKind >= 0 ? originKind : BiomeAt(position) * 3;
            if (!fruit)
            {
                Color[] foodColors = {
                    new Color(.80f, 1f, .75f), new Color(1f, .83f, .58f),
                    new Color(.71f, .87f, 1f), new Color(.63f, .97f, .96f)
                };
                obj.GetComponent<SpriteRenderer>().color = foodColors[Mathf.Clamp(source / 3, 0, 3)];
            }
            pickups.Add(new Pickup { Object = obj, Position = position, Fruit = fruit,
                OriginKind = source,
                Life = fruit ? 30 : 22, BitesLeft = fruit ? 2 : 3, BiteClock = 0 });
        }

        private Vector2 RandomNearPlayer(float minimum, float maximum)
        {
            var vector = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(minimum, maximum);
            var point = playerPosition + vector;
            point.x = Mathf.Clamp(point.x, -WorldHalfWidth + .5f, WorldHalfWidth - .5f);
            point.y = Mathf.Clamp(point.y, -WorldHalfHeight + .5f, WorldHalfHeight - .5f);
            return point;
        }

        private Vector2 RandomWaterNearPlayer()
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector2 candidate = RandomNearPlayer(2.5f, 5f);
                if (BiomeAt(candidate) == 3 && WaterDepthAt(candidate) > 0 &&
                    enemies.All(enemy => Vector2.Distance(enemy.Position, candidate) > 1.8f))
                    return candidate;
            }
            Vector2 fallback = new Vector2(Mathf.Clamp(playerPosition.x + 5f,
                -WorldHalfWidth + .5f, WorldHalfWidth - .5f), playerPosition.y);
            return WaterDepthAt(fallback) > 0 ? fallback : playerPosition;
        }

        private int BiomeAt(Vector2 p)
        {
            float verticalEdge = Mathf.Sin(p.y * .18f) * 2.2f + Mathf.Sin(p.y * .41f) * .9f;
            float horizontalEdge = Mathf.Sin(p.x * .13f) * 2.5f + Mathf.Sin(p.x * .35f) * .8f;
            return (p.x >= verticalEdge ? 1 : 0) + (p.y < horizontalEdge ? 2 : 0);
        }

        private void StartRun()
        {
            foreach (var enemy in enemies)
            {
                if (enemy.Telegraph != null) Destroy(enemy.Telegraph);
                if (enemy.SpecialTelegraph != null) Destroy(enemy.SpecialTelegraph);
                if (enemy.PulseTelegraph != null) Destroy(enemy.PulseTelegraph);
                Destroy(enemy.Object);
            }
            foreach (var pickup in pickups) Destroy(pickup.Object);
            foreach (var spark in sparks) Destroy(spark.Object);
            foreach (var cloud in inkClouds) Destroy(cloud.Object);
            foreach (var wave in shockwaves) Destroy(wave.Object);
            enemies.Clear(); pickups.Clear(); sparks.Clear(); inkClouds.Clear(); shockwaves.Clear(); unlocked.Clear(); unlockHistory.Clear(); visited.Clear();
            floatingLabels.Clear(); shakeTime = 0; shakePower = 0;
            unlocked.Add("base");
            playerPosition = new Vector2(10.5f, -13f); direction = Vector2.right;
            maxHp = 100 + bankHp * 10; hp = maxHp; attack = 10 + bankAttack * 2;
            defense = 2; speed = 0; regeneration = 0; xp = 0; xpTarget = 45; evoPoints = 5;
            scent = 0; bossSurvival = 0; pendingChoices = 0; victoryBySurvival = false;
            offers.Clear();
            elapsed = 0; level = 1; crab = 0; kills = 0; consumed = 0;
            attackClock = 0; dashClock = 0; dashTime = 0; invulnerable = 0; guardTime = 0;
            parryWindow = 0; shotClock = 0;
            buildSkillClock = 0; buildSkillUses = 0; totalExperience = 0; selectedSkillStyle = "";
            firstChoiceSecond = -1; ecologyEventsTriggered = 0; bossPulseHits = 0; bossPulseDodges = 0;
            coastEncounterTarget = null; coastEncounterKind = 0; coastEncounterStatus = 0;
            reefPulls = 0; coastEncounterDeadline = 0; coastDecision = 0; returnSchoolSeen = false;
            Array.Clear(foodAffinity, 0, foodAffinity.Length);
            Array.Clear(choicesByMinute, 0, choicesByMinute.Length);
            playerAnimationClock = 0; playerAttackPose = 0;
            feastTime = 0; feastStacks = 0;
            deepExposure = 0; diveTime = 0; waterWakeClock = 0; lastWaterDepth = -1;
            playerVenomTime = 0; playerChillTime = 0;
            coastChoiceTaken = false; coastChoiceRequired = false;
            spawnClock = 1.5f; fruitClock = 2;
            nextEcologyEvent = 65f; ecologyEventTime = 0; ecologyEventWarned = false; ecologyEventName = "";
            bossSpawned = false; boss = null; zeroBonus = false; immortalitySpent = false;
            hasHit = false; hasResource = false; hasEvolved = false; lastDamageSource = "";
            playerObject.SetActive(true); playerObject.transform.position = playerPosition;
            palette = new Color(.66f, .97f, .88f);
            RebuildPlayerFrames();
            playerRenderer.color = Color.white;
            worldCamera.transform.position = new Vector3(playerPosition.x, playerPosition.y, -10);
            SpawnEnemy(new Vector2(17.5f, -12.4f), false, 9);
            SpawnEnemy(new Vector2(18.4f, -12f), false, 9);
            SpawnEnemy(new Vector2(19f, -13.2f), false, 9);
            SpawnEnemy(new Vector2(12f, -11.8f), false, 10);
            SpawnEnemy(new Vector2(13.6f, -14.1f), false, 10);
            SpawnEnemy(new Vector2(23.5f, -13f), false, 11);
            SpawnPickup(new Vector2(10f, -11.5f), true);
            SpawnPickup(new Vector2(12.5f, -12.1f), false);
            screen = Screen.Playing;
            Notify("潮线试玩：观察鱼群、潮底寄居蟹与电鳐；22 秒后选择水域适应", 7);
        }

        private void EndRun(bool victory)
        {
            if (!victory && unlocked.Contains("h_jellyfish_immortal") && !immortalitySpent)
            {
                immortalitySpent = true; hp = maxHp * .5f; invulnerable = 2.2f;
                Notify("灯塔水母：生命回溯", 4); return;
            }
            if (screen == Screen.Result) return;
            string tempo = string.Join(" / ", choicesByMinute.Take(6)
                .Select((count, minute) => (minute + 1) + "分:" + count).ToArray());
            Debug.Log("[CrabRun] duration=" + Mathf.RoundToInt(elapsed) + "s level=" + level +
                " xp=" + totalExperience + " choices=" + tempo + " style=" + CurrentBuildStyle() +
                " firstChoice=" + firstChoiceSecond + "s events=" + ecologyEventsTriggered +
                " coastTrial=" + coastEncounterStatus + " coastDecision=" + coastDecision +
                " returnSchool=" + returnSchoolSeen +
                " pulseHits=" + bossPulseHits + " pulseDodges=" + bossPulseDodges +
                " skillUses=" + buildSkillUses + " kills=" + kills + " meals=" + consumed);
            int reward = 2 + kills / 5 + (victory ? 12 : 0);
            bankPoints += reward; SaveBank();
            if (victory)
            {
                resultTitle = victoryBySurvival ? "退潮时仍在呼吸" :
                    crab >= 15 ? "超蟹化 · 甲壳之王" : crab >= 10 ? "蟹化 · 潮汐继承者" : crab == 0 ? "纯净进化 · 逆流而生" : "混合进化 · 未定之形";
                resultBody = victoryBySurvival ? "你没有杀死顶级掠食者。它失去了你的气味，潮水替你结束了这场追逐。" :
                    "顶级掠食者倒下了。你吃过的每一口，都留在了这副身体里。";
            }
            else
            {
                resultTitle = "演化中止";
                resultBody = "生态没有为失败停下。最后一次伤害来自" + (string.IsNullOrEmpty(lastDamageSource) ? "未知威胁" : lastDamageSource) +
                    "。下一局可以考虑调整进化路线或冲刺时机。";
            }
            var build = string.Join("、", unlockHistory.Reverse<string>().Take(5).Reverse().Select(id => CrabData.ById[id].Name));
            resultBody += "\n本局构筑：" + (string.IsNullOrEmpty(build) ? "未形成" : build) +
                "\n击杀 " + kills + "  ·  吞噬 " + consumed + "  ·  进化 " + (unlocked.Count - 1) + "  ·  获得基因点 +" + reward +
                "\n获得经验 " + totalExperience + "  ·  流派技 " + buildSkillUses + " 次" +
                "\n进化节奏  " + tempo +
                "\n首选 " + (firstChoiceSecond < 0 ? "未发生" : firstChoiceSecond + " 秒") +
                "  ·  生态异动 " + ecologyEventsTriggered + " 次" +
                "  ·  潮息躲避 " + bossPulseDodges + " 次" +
                "\n潮线试炼 " + (coastEncounterStatus == 2 ? "完成" : "未完成") +
                "  ·  搁浅鱼群 " + (coastDecision == 1 ? "吞食" : coastDecision == 2 ? "放生" : "未遇见");
            screen = Screen.Result;
        }

        private bool HiddenReady(EvolutionNode node)
        {
            switch (node.Id)
            {
                case "h_pistol_shrimp": return kills >= 15;
                case "h_jellyfish_immortal": return consumed >= 10;
                case "h_tardigrade": return visited.Count >= 4;
                case "h_chimera": return unlocked.Any(id => id.StartsWith("a_")) &&
                    unlocked.Any(id => id.StartsWith("m_")) && unlocked.Any(id => id.StartsWith("v_"));
                case "h_primordial": return crab == 0 && kills >= 20;
                default: return true;
            }
        }

        private bool CanUnlock(EvolutionNode node)
        {
            if (unlocked.Contains(node.Id) || node.Id == "base") return false;
            if (node.Id == "m_tidefin" && unlocked.Contains("a_reefclaw") ||
                node.Id == "a_reefclaw" && unlocked.Contains("m_tidefin")) return false;
            if (node.Id == "s_chaos" && crab != 0) return false;
            if (node.Hidden && !HiddenReady(node)) return false;
            return node.Requires.All(unlocked.Contains);
        }

        private void Unlock(EvolutionNode node)
        {
            if (!CanUnlock(node)) return;
            if (node.Id == "m_tidefin" || node.Id == "a_reefclaw")
            { coastChoiceTaken = true; coastChoiceRequired = false; }
            hasEvolved = true;
            unlocked.Add(node.Id); unlockHistory.Add(node.Id);
            string unlockedStyle = BuildStyle(node.Id);
            if (selectedSkillStyle.Length == 0 && HasActiveSkill(unlockedStyle))
                selectedSkillStyle = unlockedStyle;
            maxHp += node.Hp; hp += node.Hp;
            attack += node.Attack; defense += node.Defense; speed += node.Speed; regeneration += node.Regeneration;
            int before = crab; crab += node.Crab;
            if (before < 5 && crab >= 5) { maxHp += 20; hp += 20; defense += 5; speed += 3; Notify("初阶蟹化：甲壳开始成形"); }
            if (before < 10 && crab >= 10) { maxHp += 30; hp += 30; attack += 10; defense += 8; Notify("完全蟹化：帝王之钳苏醒"); }
            if (before < 15 && crab >= 15) { maxHp += 50; hp += 50; attack += 12; defense += 12; speed -= 5; Notify("超蟹化：再无退路"); }
            if (crab == 0 && unlocked.Count >= 6 && !zeroBonus)
            { zeroBonus = true; speed += 15; attack += 8; Notify("反蟹化觉醒：保留原初之形"); }
            palette = unlocked.Contains("m_tidefin") ? new Color(.42f, .80f, .95f) :
                unlocked.Contains("a_reefclaw") ? new Color(.98f, .62f, .39f) :
                crab >= 10 ? new Color(1f, .57f, .4f) :
                unlocked.Contains("v_spine") ? new Color(.65f, .98f, .65f) :
                unlocked.Contains("m_tent") ? new Color(.8f, .69f, 1f) : new Color(.66f, .97f, .88f);
            RebuildPlayerFrames();
            Emit(playerPosition, palette, 24);
            PlaySound(evolutionSound);
            if (notificationClock <= 0) Notify("获得进化：" + node.Name);
        }

        private void RebuildPlayerFrames()
        {
            var previous = playerFrames;
            int shape = crab >= 5 || unlocked.Contains("a_claw1") || unlocked.Contains("a_reefclaw") ? 1 : 0;
            playerFrames = new Sprite[5];
            for (int frame = 0; frame < playerFrames.Length; frame++)
                playerFrames[frame] = MakeCreatureSprite(palette, shape, unlocked.Contains("m_tent"),
                    unlocked.Contains("v_wing"), unlocked.Contains("v_spine"), unlocked, frame);
            playerRenderer.sprite = playerFrames[0];
            if (previous == null) return;
            foreach (var sprite in previous)
            {
                if (sprite == null) continue;
                var texture = sprite.texture;
                Destroy(sprite);
                Destroy(texture);
            }
        }

        private void LoadBank()
        {
            bankPoints = PlayerPrefs.GetInt("CrabBankPoints", 0);
            bankHp = PlayerPrefs.GetInt("CrabBankHp", 0);
            bankAttack = PlayerPrefs.GetInt("CrabBankAttack", 0);
        }
        private void SaveBank()
        {
            PlayerPrefs.SetInt("CrabBankPoints", bankPoints);
            PlayerPrefs.SetInt("CrabBankHp", bankHp);
            PlayerPrefs.SetInt("CrabBankAttack", bankAttack);
            PlayerPrefs.Save();
        }
        private void BuyBank(bool health)
        {
            int rank = health ? bankHp : bankAttack;
            int cost = 6 + rank * 5;
            if (rank >= 5 || bankPoints < cost) return;
            bankPoints -= cost;
            if (health) bankHp++; else bankAttack++;
            SaveBank();
        }
        private void Notify(string message, float duration = 3.3f) { notification = message; notificationClock = duration; }

        private static AudioClip MakeTone(string name, float firstHz, float lastHz, float seconds, float gain)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(seconds * sampleRate);
            var samples = new float[count];
            float phase = 0;
            for (int i = 0; i < count; i++)
            {
                float progress = i / (float)count;
                phase += Mathf.PI * 2f * Mathf.Lerp(firstHz, lastHz, progress) / sampleRate;
                float envelope = Mathf.Sin(Mathf.PI * progress) * (1f - progress * .35f);
                samples[i] = Mathf.Sin(phase) * envelope * gain;
            }
            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void PlaySound(AudioClip clip)
        {
            if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip);
        }

        private void AddFloating(Vector2 position, string value, Color tint)
        {
            if (floatingLabels.Count >= 36) floatingLabels.RemoveAt(0);
            floatingLabels.Add(new FloatingLabel { Position = position + Vector2.up * .65f,
                Value = value, Tint = tint, Life = .75f });
        }

        private void ShowPlayerDamage(float amount)
        {
            AddFloating(playerPosition, "-" + Mathf.CeilToInt(amount), new Color(1f, .47f, .47f));
            shakeTime = Mathf.Max(shakeTime, .18f); shakePower = .34f;
            PlaySound(hurtSound);
        }

        private void UpdateFloatingLabels(float dt)
        {
            foreach (var label in floatingLabels.ToArray())
            {
                label.Life -= dt;
                label.Position += Vector2.up * dt * .75f;
                if (label.Life <= 0) floatingLabels.Remove(label);
            }
        }

        private void DrawFloatingLabels()
        {
            float scale = Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
            float offsetX = (UnityEngine.Screen.width - 1280 * scale) * .5f;
            float offsetY = (UnityEngine.Screen.height - 720 * scale) * .5f;
            foreach (var label in floatingLabels)
            {
                var point = worldCamera.WorldToScreenPoint(label.Position);
                if (point.z <= 0) continue;
                float x = (point.x - offsetX) / scale;
                float y = (UnityEngine.Screen.height - point.y - offsetY) / scale;
                var style = new GUIStyle(enemyName) { fontSize = 19 };
                Color tint = label.Tint; tint.a = Mathf.Clamp01(label.Life / .35f);
                style.normal.textColor = tint;
                Text(new Rect(x - 42, y - 18, 84, 27), label.Value, style);
            }
        }

        private void BuildWorld()
        {
            scenery.Add(MakeSpriteObject("连续生态地貌", MakeTerrain(), Vector2.zero, -10, 1));
            var random = new System.Random(42177);
            for (int biome = 0; biome < 4; biome++)
            {
                Vector2 center = new Vector2(biome % 2 == 0 ? -24 : 24, biome < 2 ? 16 : -16);
                for (int i = 0; i < 72; i++)
                {
                    int variant = i % 4;
                    float x = (float)random.NextDouble() * 45f - 22.5f;
                    float y = (float)random.NextDouble() * 29f - 14.5f;
                    Vector2 pos = center + new Vector2(x, y);
                    if (pos.sqrMagnitude < 12f) continue;
                    if (biome == 3)
                    {
                        int depth = WaterDepthAt(pos);
                        if (depth == 0)
                        {
                            if (i % 3 != 0) continue;
                            variant = 3;
                        }
                        else if (depth == 1) variant = i % 2 == 0 ? 1 : 3;
                        else variant = i % 3;
                    }
                    float scale = variant == 0 ? 1.15f + (float)random.NextDouble() * .5f :
                        .62f + (float)random.NextDouble() * .55f;
                    var obj = MakeSpriteObject("景物 · " + CrabData.Biomes[biome],
                        sprites["prop" + biome + "_" + variant], pos, -2, scale);
                    scenery.Add(obj);
                }
            }
        }

        private Sprite MakeTerrain()
        {
            const int width = 768, height = 512;
            var random = new System.Random(1601);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color[] colors = { new Color(.17f,.35f,.21f), new Color(.54f,.39f,.23f),
                new Color(.68f,.79f,.83f), new Color(.13f,.43f,.54f) };
            Color[] accent = { new Color(.27f,.47f,.25f), new Color(.69f,.53f,.30f),
                new Color(.87f,.92f,.89f), new Color(.24f,.60f,.65f) };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Vector2 world = new Vector2((x - width * .5f) / 8f, (y - height * .5f) / 8f);
                int biome = BiomeAt(world);
                int localX = x - (biome % 2 == 0 ? 0 : 384);
                int localY = y - (biome < 2 ? 256 : 0);
                float broad = Mathf.PerlinNoise((x + biome * 91) * .014f, (y + biome * 37) * .014f);
                float small = Mathf.PerlinNoise((x + biome * 49) * .065f, (y + biome * 23) * .065f);
                float grain = (float)random.NextDouble() * .035f;
                Color c = Color.Lerp(colors[biome], accent[biome], Mathf.Clamp01((broad - .25f) * 1.2f + small * .28f));
                if (biome == 0)
                {
                    float creek = 195f + Mathf.Sin(localY * .028f) * 26f + Mathf.Sin(localY * .081f) * 9f;
                    float distance = Mathf.Abs(localX - creek);
                    if (distance < 19f) c = Color.Lerp(new Color(.10f,.32f,.37f), new Color(.24f,.55f,.53f), small);
                    else if (distance < 26f) c = new Color(.38f,.37f,.22f);
                    else if (small > .72f && broad > .46f) c = Color.Lerp(c, new Color(.36f,.52f,.30f), .42f);
                }
                else if (biome == 1)
                {
                    float ridge = Mathf.Sin(localX * .048f + localY * .018f) + Mathf.Sin(localY * .035f);
                    if (ridge > 1.15f) c = Color.Lerp(c, new Color(.77f,.62f,.36f), .58f);
                    else if (broad < .28f) c = Color.Lerp(c, new Color(.39f,.34f,.27f), .52f);
                }
                else if (biome == 2)
                {
                    float ice = Mathf.PerlinNoise((x + 40) * .023f, (y + 70) * .023f);
                    if (ice < .31f) c = Color.Lerp(new Color(.31f,.55f,.63f), new Color(.46f,.70f,.74f), small);
                    else if (small > .68f) c = Color.Lerp(c, Color.white, .23f);
                }
                else
                {
                    float fromShore = world.x - CoastlineAt(world.y);
                    if (fromShore < 0)
                    {
                        c = Color.Lerp(new Color(.59f,.48f,.31f), new Color(.77f,.66f,.43f), broad);
                        if (fromShore < -3f && small > .72f) c = Color.Lerp(c, new Color(.42f,.56f,.35f), .45f);
                    }
                    else if (fromShore < 8f)
                    {
                        c = Color.Lerp(new Color(.22f,.58f,.65f), new Color(.39f,.76f,.74f), small);
                        if (Mathf.Sin(world.x * 1.8f + world.y * .9f) > .86f && small > .5f)
                            c = Color.Lerp(c, new Color(.67f,.90f,.87f), .44f);
                    }
                    else
                    {
                        c = Color.Lerp(new Color(.06f,.26f,.41f), new Color(.13f,.42f,.55f), broad);
                        if (small > .7f) c = Color.Lerp(c, new Color(.19f,.52f,.54f), .35f);
                    }
                    if (Mathf.Abs(fromShore) < .55f)
                        c = Color.Lerp(c, new Color(.85f,.94f,.83f), .73f);
                    else if (Mathf.Abs(fromShore - 8f) < .28f)
                        c = Color.Lerp(c, new Color(.39f,.70f,.72f), .5f);
                }
                pixels[y * width + x] = new Color(c.r + grain, c.g + grain, c.b + grain, 1);
            }
            tex.SetPixels(pixels); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 8);
        }

        private GameObject MakeSpriteObject(string name, Sprite sprite, Vector2 position, int order, float size)
        {
            var obj = new GameObject(name);
            obj.transform.position = position;
            obj.transform.localScale = Vector3.one * size;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sortingOrder = order;
            return obj;
        }

        private void BuildSprites()
        {
            sprites["player"] = MakeCreatureSprite(new Color(.66f, .97f, .88f), 0);
            sprites["crab"] = MakeCreatureSprite(new Color(1f, .49f, .35f), 1);
            bossFrames = Enumerable.Range(0, 5)
                .Select(frame => MakeCreatureSprite(new Color(.72f, .22f, .28f), 2,
                    false, false, false, null, frame)).ToArray();
            sprites["boss"] = bossFrames[0];
            Color[] enemyColors = {
                new Color(.89f,.45f,.35f), new Color(.58f,.78f,.42f), new Color(.75f,.43f,.32f),
                new Color(.95f,.72f,.38f), new Color(.76f,.60f,.43f), new Color(.82f,.45f,.31f),
                new Color(.56f,.79f,.88f), new Color(.74f,.84f,.93f), new Color(.78f,.88f,.96f),
                new Color(.44f,.78f,.84f), new Color(.44f,.62f,.85f), new Color(.74f,.43f,.81f)
            };
            for (int i = 0; i < enemyColors.Length; i++)
            {
                enemyFrames[i] = new Sprite[5];
                for (int frame = 0; frame < 5; frame++)
                    enemyFrames[i][frame] = MakeEnemySprite(i, enemyColors[i], frame);
                sprites["enemy" + i] = enemyFrames[i][0];
            }
            sprites["fruit"] = MakeFoodSprite(true);
            sprites["meat"] = MakeFoodSprite(false);
            for (int biome = 0; biome < 4; biome++)
                for (int variant = 0; variant < 4; variant++)
                    sprites["prop" + biome + "_" + variant] = MakeScenerySprite(biome, variant);
            sprites["spark"] = MakeOrb(Color.white, Color.white);
            sprites["ink"] = MakeOrb(new Color(.29f, .17f, .47f), new Color(.51f, .32f, .72f));
            sprites["shock"] = MakeOrb(new Color(.36f, .80f, 1f), Color.white);
            sprites["attackArc"] = MakeAttackArc();
            sprites["form_tidefin"] = MakeCreatureSprite(new Color(.42f,.80f,.95f), 0, false, false, false,
                new HashSet<string> { "m_tidefin" });
            sprites["form_reefclaw"] = MakeCreatureSprite(new Color(.98f,.62f,.39f), 1, false, false, false,
                new HashSet<string> { "a_reefclaw" });
            sprites["form_poison"] = MakeCreatureSprite(new Color(.66f,.91f,.62f), 0, false, false, true,
                new HashSet<string> { "v_spine", "v_fang", "v_toxin_sac" });
            sprites["form_reflect"] = MakeCreatureSprite(new Color(.70f,.83f,.95f), 1, false, false, false,
                new HashSet<string> { "a_shell", "s_crystal", "s_mirror_shell" });
            sprites["form_bleed"] = MakeCreatureSprite(new Color(.93f,.61f,.57f), 0, false, true, true,
                new HashSet<string> { "v_spine", "v_limb", "v_claw", "v_hemorrhage", "v_wing" });
            sprites["form_control"] = MakeCreatureSprite(new Color(.70f,.62f,.91f), 0, true, false, false,
                new HashSet<string> { "m_tent", "m_ink", "m_smoke_grasp" });
            sprites["form_feast"] = MakeCreatureSprite(new Color(.77f,.87f,.63f), 0, false, false, false,
                new HashSet<string> { "s_absorb", "s_gorge", "s_fungus" });
        }

        private void ExportArt(string path)
        {
            sprites["form_claw"] = MakeCreatureSprite(new Color(.93f,.55f,.41f), 1, false, false, false,
                new HashSet<string> { "a_claw1", "a_shell", "a_claw2", "a_eye", "a_armor" });
            sprites["form_ink"] = MakeCreatureSprite(new Color(.75f,.63f,.95f), 0, true, false, false,
                new HashSet<string> { "m_tent", "m_ink", "m_sucker", "m_bigeye", "m_color" });
            sprites["form_wing"] = MakeCreatureSprite(new Color(.67f,.93f,.64f), 0, false, true, true,
                new HashSet<string> { "v_spine", "v_limb", "v_claw", "v_jaw", "v_fang", "v_wing" });
            sprites["form_symbiosis"] = MakeCreatureSprite(new Color(.65f,.86f,.69f), 0, false, false, false,
                new HashSet<string> { "s_absorb", "s_photo", "s_crystal", "s_fungus" });
            sprites["form_hybrid"] = MakeCreatureSprite(new Color(.91f,.67f,.62f), 1, true, true, true,
                new HashSet<string> { "a_claw1", "a_claw2", "m_tent", "m_beak", "v_spine", "v_wing", "s_crystal" });
            string[] ids = { "player", "crab", "boss", "enemy0", "enemy1", "enemy2", "enemy3",
                "enemy4", "enemy5", "enemy6", "enemy7", "enemy8", "enemy9", "enemy10", "enemy11",
                "fruit", "meat", "form_claw", "form_ink", "form_wing", "form_symbiosis", "form_hybrid",
                "form_tidefin", "form_reefclaw" };
            const int tile = 128, columns = 5, rows = 5;
            var atlas = new Texture2D(columns * tile, rows * tile, TextureFormat.RGBA32, false);
            var dark = new Color(.08f, .14f, .15f, 1f);
            for (int y = 0; y < atlas.height; y++) for (int x = 0; x < atlas.width; x++)
                atlas.SetPixel(x, y, dark);
            for (int i = 0; i < ids.Length; i++)
            {
                var texture = sprites[ids[i]].texture;
                BlitSpriteToAtlas(atlas, texture, i % columns * tile,
                    (rows - 1 - i / columns) * tile, tile);
            }
            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            Debug.Log("[CrabArt] " + path);
            Application.Quit();
        }

        private void ExportTerrain(string path)
        {
            var terrain = MakeTerrain();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, terrain.texture.EncodeToPNG());
            Debug.Log("[CrabTerrain] " + path);
            Application.Quit();
        }

        private void ExportMotion(string path)
        {
            var tidefin = Enumerable.Range(0, 5).Select(frame => MakeCreatureSprite(
                new Color(.42f,.80f,.95f), 0, false, false, false,
                new HashSet<string> { "m_tidefin" }, frame)).ToArray();
            var reefclaw = Enumerable.Range(0, 5).Select(frame => MakeCreatureSprite(
                new Color(.98f,.62f,.39f), 1, false, false, false,
                new HashSet<string> { "a_reefclaw" }, frame)).ToArray();
            Sprite[][] rows = { playerFrames, enemyFrames[9], enemyFrames[10], enemyFrames[11],
                bossFrames, tidefin, reefclaw };
            const int tile = 128;
            var atlas = new Texture2D(tile * 5, tile * rows.Length, TextureFormat.RGBA32, false);
            var background = new Color(.08f, .14f, .15f, 1f);
            for (int y = 0; y < atlas.height; y++) for (int x = 0; x < atlas.width; x++)
                atlas.SetPixel(x, y, background);
            for (int row = 0; row < rows.Length; row++) for (int frame = 0; frame < 5; frame++)
            {
                var texture = rows[row][frame].texture;
                BlitSpriteToAtlas(atlas, texture, frame * tile,
                    (rows.Length - 1 - row) * tile, tile);
            }
            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            Debug.Log("[CrabMotion] " + path);
            Application.Quit();
        }

        private void ExportBuildArt(string path)
        {
            string[] ids = { "form_poison", "form_reflect", "form_bleed", "form_control", "form_feast" };
            const int tile = 128;
            var atlas = new Texture2D(tile * ids.Length, tile, TextureFormat.RGBA32, false);
            var background = new Color(.08f, .14f, .15f, 1f);
            for (int y = 0; y < atlas.height; y++) for (int x = 0; x < atlas.width; x++)
                atlas.SetPixel(x, y, background);
            for (int i = 0; i < ids.Length; i++)
            {
                var source = sprites[ids[i]].texture;
                BlitSpriteToAtlas(atlas, source, i * tile, 0, tile);
            }
            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            Debug.Log("[CrabBuildArt] " + path);
            Application.Quit();
        }

        private static void BlitSpriteToAtlas(Texture2D atlas, Texture2D source,
            int tileX, int tileY, int tileSize)
        {
            float scale = Mathf.Min(2f, (tileSize - 8f) / source.width,
                (tileSize - 8f) / source.height);
            int width = Mathf.RoundToInt(source.width * scale);
            int height = Mathf.RoundToInt(source.height * scale);
            int left = tileX + (tileSize - width) / 2;
            int bottom = tileY + (tileSize - height) / 2;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                var pixel = source.GetPixel(Mathf.Min(source.width - 1,
                    Mathf.FloorToInt(x / scale)), Mathf.Min(source.height - 1,
                    Mathf.FloorToInt(y / scale)));
                if (pixel.a > 0) atlas.SetPixel(left + x, bottom + y, pixel);
            }
        }

        private IEnumerator CaptureAfterFrame()
        {
            yield return new WaitForSecondsRealtime(.8f);
            yield return new WaitForEndOfFrame();
            CaptureWorldFrame(capturePath);
            Debug.Log("[CrabCapture] " + capturePath);
            Application.Quit();
        }

        private IEnumerator CaptureGuiAfterFrame()
        {
            yield return new WaitForSecondsRealtime(.8f);
            yield return new WaitForEndOfFrame();
            CaptureWorldFrame(capturePath);
            Debug.Log("[CrabCapture] ui=" + capturePath);
            Application.Quit();
        }

        private IEnumerator CaptureSequence()
        {
            yield return new WaitForSecondsRealtime(.5f);
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSecondsRealtime(.13f);
                yield return new WaitForEndOfFrame();
                CaptureWorldFrame(Path.Combine(captureSequenceDirectory, "frame-" + i.ToString("D2") + ".png"));
            }
            Debug.Log("[CrabCapture] sequence=" + captureSequenceDirectory);
            Application.Quit();
        }

        private void CaptureWorldFrame(string path)
        {
            var target = new RenderTexture(1280, 720, 16);
            var previousTarget = worldCamera.targetTexture;
            var previousActive = RenderTexture.active;
            worldCamera.targetTexture = target;
            worldCamera.Render();
            RenderTexture.active = target;
            var frame = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
            frame.Apply();
            File.WriteAllBytes(path, frame.EncodeToPNG());
            worldCamera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            Destroy(target);
            Destroy(frame);
        }

        private Sprite MakeAttackArc()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = x - 63.5f, dy = y - 63.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Abs(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg);
                if (distance < 17 || distance > 62 || angle > 47) { pixels[y * size + x] = Color.clear; continue; }
                float edge = distance > 56 || angle > 42 ? .48f : .20f;
                pixels[y * size + x] = new Color(1f, .84f, .46f, edge);
            }
            tex.SetPixels(pixels); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 64);
        }

        private Sprite MakeOrb(Color baseColor, Color highlight)
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                pixels[y * 32 + x] = d < 12.5f ? Color.Lerp(highlight, baseColor, Mathf.Clamp01((x + y) / 52f)) : Color.clear;
            }
            tex.SetPixels(pixels); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(.5f, .5f), 32);
        }

        private Sprite MakeCreatureSprite(Color body, int shape, bool tentacles = false, bool wings = false,
            bool spine = false, HashSet<string> traits = null, int frame = 0)
        {
            const int size = CreatureCanvasSize;
            var pixels = new Color[size * size];
            Color shade = Color.Lerp(body, Color.black, .52f);
            Color light = Color.Lerp(body, Color.white, .42f);
            Color seam = Color.Lerp(body, Color.black, .28f);
            int swing = frame == 1 ? 4 : frame == 3 ? -4 : frame == 2 ? 2 : 0;
            bool striking = frame == 4;
            bool Has(string id) => traits != null && traits.Contains(id);
            bool largeClaw = Has("a_claw2") || Has("a_king") || Has("a_coconut") || Has("h_pistol_shrimp");
            bool plated = Has("a_shell") || Has("a_armor") || Has("a_king");
            bool tidefin = Has("m_tidefin"), reefclaw = Has("a_reefclaw");
            bool dragon = Has("v_dragon");
            wings |= dragon;
            spine |= dragon;
            if (wings)
            {
                Stroke(pixels, size, 18, 34, 5, 51 + swing, shade, 5);
                Stroke(pixels, size, 5, 51 + swing, 6, 28 + swing, light, 3);
                Stroke(pixels, size, 46, 34, 59, 51 - swing, shade, 5);
                Stroke(pixels, size, 59, 51 - swing, 58, 28 - swing, light, 3);
            }
            if (tidefin)
            {
                Color fin = new Color(.35f, .72f, .90f);
                Stroke(pixels, size, 20, 28, 9, 20 + swing, shade, 3.8f);
                Stroke(pixels, size, 9, 20 + swing, 18, 15 + swing, fin, 3.5f);
                Stroke(pixels, size, 44, 28, 55, 20 - swing, shade, 3.8f);
                Stroke(pixels, size, 55, 20 - swing, 46, 15 - swing, fin, 3.5f);
                Stroke(pixels, size, 32, 18, 32 + swing, 4, shade, 7);
                Stroke(pixels, size, 32 + swing, 4, 24 + swing, 11, fin, 4);
                Stroke(pixels, size, 32 + swing, 4, 40 + swing, 11, fin, 4);
            }
            if (spine || shape == 2)
                for (int i = 0; i < 4; i++)
                    Stroke(pixels, size, 20 + i * 8, 24, 17 + i * 9, 7 + (i % 2) * 3, shade, 3.5f);
            if (shape > 0)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float root = 32 + side * (15 + i * 2);
                        float knee = 32 + side * (24 + i);
                        int step = (i % 2 == 0 ? 1 : -1) * side * swing;
                        Stroke(pixels, size, root, 25 + i * 5, knee, 22 + i * 3 + step, shade, 3.1f);
                        Stroke(pixels, size, knee, 22 + i * 3 + step,
                            knee + side * 4, 12 + i * 2 + step, body, 2.5f);
                    }
                    int clawLift = striking ? 6 : side * swing / 2;
                    Stroke(pixels, size, 32 + side * 18, 35, 32 + side * 26, 43 + clawLift, shade, 4.5f);
                    Disk(pixels, size, 32 + side * 27, 45 + clawLift,
                        shape == 2 ? 8 : reefclaw && side < 0 ? 12 : largeClaw ?
                        side < 0 && Has("h_pistol_shrimp") ? 11 : 9 : 6.5f, body);
                    Stroke(pixels, size, 32 + side * 27, 47 + clawLift,
                        32 + side * 30, 53 + clawLift, light, 2.2f);
                    Stroke(pixels, size, 32 + side * 27, 47 + clawLift,
                        32 + side * 22, 52 + clawLift, shade, 2.2f);
                }
            }
            else
            {
                // Unarmoured forms have one tapering foot, not paired limbs or raised claws.
                Stroke(pixels, size, 32, 21, 32 + swing, 5, shade, 5.5f);
                Stroke(pixels, size, 32, 19, 32 + swing, 7, body, 3.8f);
                Disk(pixels, size, 32 + swing, 6, 3.5f, body);
            }
            if (tentacles)
            {
                Stroke(pixels, size, 15, 27, 5, 20 + swing, shade, 3.3f);
                Stroke(pixels, size, 5, 20 + swing, 8, 9 + swing, light, 2.5f);
                Stroke(pixels, size, 49, 27, 59, 20 - swing, shade, 3.3f);
                Stroke(pixels, size, 59, 20 - swing, 56, 9 - swing, light, 2.5f);
                if (Has("m_sucker"))
                {
                    Disk(pixels,size,6,18,2,new Color(.94f,.73f,.84f));
                    Disk(pixels,size,58,18,2,new Color(.94f,.73f,.84f));
                }
                if (Has("m_kraken"))
                {
                    Stroke(pixels,size,12,26,4,31,new Color(.55f,.37f,.77f),3);
                    Stroke(pixels,size,52,26,60,31,new Color(.55f,.37f,.77f),3);
                }
            }
            if (Has("v_limb") && shape == 0)
            {
                Stroke(pixels,size,20,22,14,12,shade,3.5f);
                Stroke(pixels,size,44,22,50,12,shade,3.5f);
            }
            if (Has("h_jellyfish_immortal"))
            {
                Stroke(pixels,size,23,18,20,8,new Color(.78f,.67f,.90f),1.8f);
                Stroke(pixels,size,41,18,44,8,new Color(.78f,.67f,.90f),1.8f);
            }
            if (Has("h_tardigrade"))
            {
                for(int i=0;i<3;i++)
                {
                    Disk(pixels,size,13,20+i*7,3.2f,shade);
                    Disk(pixels,size,51,20+i*7,3.2f,shade);
                }
            }
            if (Has("m_ink")) Disk(pixels,size,32,14,7,new Color(.40f,.27f,.54f));
            if (shape == 0)
            {
                int mantleWidth = frame == 2 ? 12 : 14;
                Ellipse(pixels, size, 32, 28, mantleWidth, 20, shade);
                Ellipse(pixels, size, 32, 32, 12, frame == 2 ? 15 : 17, body);
                Ellipse(pixels, size, 28, 35, 4, 11, light);
                Stroke(pixels, size, 23, 19, 22, 35 + swing / 3, seam, 1.7f);
                Stroke(pixels, size, 41, 19, 42, 35 - swing / 3, seam, 1.7f);
                Stroke(pixels, size, 29, 14, 28, 25, light, 1.4f);
                Stroke(pixels, size, 36, 14, 37, 25, light, 1.4f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float rootX = 32 + side * 6;
                    float tipX = rootX + side * (frame == 1 ? 2 : frame == 3 ? -1 : 0);
                    Stroke(pixels, size, rootX, 44, tipX, 51, shade, 2.4f);
                    Stroke(pixels, size, rootX, 44, tipX, 50, body, 1.5f);
                    Disk(pixels, size, tipX, 51, 1.9f, light);
                }
                Color cerata = new Color(.94f, .66f, .55f);
                for (int i = 0; i < 3; i++)
                {
                    int y = 20 + i * 6;
                    Stroke(pixels, size, 25, y, 20 - i / 2, y + 3 + swing / 4, cerata, 1.7f);
                    Stroke(pixels, size, 39, y + 2, 44 + i / 2, y + 5 - swing / 4, cerata, 1.7f);
                }
                Disk(pixels, size, 32, 28, 2f, cerata);
            }
            else
            {
                Ellipse(pixels, size, 32, 27, shape == 2 ? 23 : 20, shape == 2 ? 18 : 16, shade);
                Ellipse(pixels, size, 32, 30, shape == 2 ? 21 : 18, shape == 2 ? 16 : 14, body);
                Ellipse(pixels, size, 25, 37, 10, 5, light);
                Stroke(pixels, size, 16, 33, 25, 27, seam, 1.8f);
                Stroke(pixels, size, 39, 27, 48, 33, seam, 1.8f);
                Stroke(pixels, size, 25, 26, 32, 23, light, 1.6f);
                Stroke(pixels, size, 32, 23, 39, 26, light, 1.6f);
                Stroke(pixels, size, 24, 31, 32, 28, seam, 1.2f);
                Stroke(pixels, size, 32, 28, 40, 31, seam, 1.2f);
                Disk(pixels, size, 19, 31, 1.8f, light);
                Disk(pixels, size, 45, 31, 1.8f, light);
                Stroke(pixels, size, 14, 37, 20, 42, light, 1.8f);
                Stroke(pixels, size, 50, 37, 44, 42, light, 1.8f);
                Disk(pixels, size, 30, 35, 1.5f, light);
                Disk(pixels, size, 35, 35, 1.5f, light);
            }
            if (plated)
            {
                Stroke(pixels,size,18,35,28,41,light,2);
                Stroke(pixels,size,28,41,40,41,light,2);
                Stroke(pixels,size,40,41,47,35,light,2);
                if (Has("a_armor") || Has("a_king"))
                {
                    Stroke(pixels,size,19,25,26,32,seam,2.7f);
                    Stroke(pixels,size,45,25,38,32,seam,2.7f);
                }
            }
            if (tidefin)
            {
                Color gill = new Color(.80f, .96f, 1f);
                for (int i = 0; i < 3; i++)
                {
                    Stroke(pixels, size, 17 + i * 4, 23, 19 + i * 4, 31, gill, 1.7f);
                    Stroke(pixels, size, 47 - i * 4, 23, 45 - i * 4, 31, gill, 1.7f);
                }
            }
            if (reefclaw)
            {
                Stroke(pixels, size, 17, 30, 31, 40, new Color(.56f, .31f, .23f), 3);
                Stroke(pixels, size, 31, 40, 47, 30, new Color(.56f, .31f, .23f), 3);
                Disk(pixels, size, 5, 45, 3.5f, new Color(.96f, .85f, .55f));
            }
            if (Has("a_side"))
            {
                Stroke(pixels,size,12,24,5,18,light,2);
                Stroke(pixels,size,52,24,59,18,light,2);
            }
            if (Has("a_regen")) Disk(pixels,size,7,44,3.2f,new Color(.48f,.88f,.62f));
            if (Has("a_coconut"))
            {
                Stroke(pixels,size,4,40,11,40,new Color(.57f,.37f,.24f),2);
                Stroke(pixels,size,53,40,60,40,new Color(.57f,.37f,.24f),2);
            }
            if (Has("a_king"))
            {
                Stroke(pixels,size,23,44,27,51,new Color(.94f,.72f,.34f),2.2f);
                Stroke(pixels,size,27,51,32,45,new Color(.94f,.72f,.34f),2.2f);
                Stroke(pixels,size,32,45,37,51,new Color(.94f,.72f,.34f),2.2f);
                Stroke(pixels,size,37,51,42,44,new Color(.94f,.72f,.34f),2.2f);
            }
            if (Has("m_color"))
            {
                Disk(pixels,size,20,33,3,new Color(.47f,.72f,.58f));
                Disk(pixels,size,43,28,2.5f,new Color(.47f,.72f,.58f));
                Disk(pixels,size,34,19,2,new Color(.47f,.72f,.58f));
            }
            if (Has("s_crystal"))
            {
                Stroke(pixels,size,17,31,10,37,new Color(.72f,.85f,.98f),3);
                Stroke(pixels,size,47,31,54,37,new Color(.72f,.85f,.98f),3);
                Disk(pixels,size,32,33,3,new Color(.83f,.93f,1f));
            }
            if (Has("s_fungus"))
            {
                Ellipse(pixels,size,18,42,5,3,new Color(.92f,.59f,.45f));
                Ellipse(pixels,size,47,39,4,3,new Color(.92f,.59f,.45f));
            }
            if (Has("s_photo"))
            {
                Stroke(pixels,size,14,36,8,44,new Color(.44f,.78f,.36f),2.5f);
                Stroke(pixels,size,50,36,56,44,new Color(.44f,.78f,.36f),2.5f);
            }
            if (Has("s_absorb")) Ellipse(pixels,size,32,22,5,3,new Color(.91f,.82f,.65f));
            if (Has("s_chaos") || Has("h_chimera"))
            {
                Disk(pixels,size,23,30,3,new Color(.82f,.47f,.83f));
                Disk(pixels,size,41,34,3,new Color(.47f,.83f,.86f));
            }
            if (Has("v_toxin_sac"))
            {
                Disk(pixels,size,18,28,4,new Color(.48f,.83f,.25f));
                Disk(pixels,size,46,28,4,new Color(.48f,.83f,.25f));
                Disk(pixels,size,31,33,2.2f,new Color(.83f,.96f,.34f));
            }
            if (Has("v_hemorrhage"))
            {
                Stroke(pixels,size,10,22,5,15,new Color(.91f,.29f,.31f),3);
                Stroke(pixels,size,54,22,59,15,new Color(.91f,.29f,.31f),3);
            }
            if (Has("s_mirror_shell"))
            {
                Stroke(pixels,size,18,32,31,45,new Color(.93f,.96f,1f),2.5f);
                Stroke(pixels,size,31,45,46,32,new Color(.93f,.96f,1f),2.5f);
                Disk(pixels,size,32,38,3,new Color(.83f,.91f,1f));
            }
            if (Has("m_smoke_grasp"))
            {
                Stroke(pixels,size,21,15,14,5,new Color(.59f,.41f,.82f),2.7f);
                Stroke(pixels,size,43,15,50,5,new Color(.59f,.41f,.82f),2.7f);
            }
            if (Has("s_gorge"))
            {
                Ellipse(pixels,size,32,24,8,5,new Color(.95f,.71f,.41f));
                Disk(pixels,size,28,24,1.8f,new Color(1f,.89f,.63f));
            }
            if (Has("h_primordial"))
            {
                Disk(pixels,size,19,26,2.2f,new Color(.82f,.91f,.78f));
                Disk(pixels,size,44,36,2.2f,new Color(.82f,.91f,.78f));
            }
            Outline(pixels, size, new Color(.055f, .12f, .14f));
            if (shape == 0)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 32 + side * 8;
                    if (frame == 2 && !Has("m_bigeye"))
                        Stroke(pixels, size, x - 2, 43, x + 2, 43, shade, 1.2f);
                    else
                    {
                        float radius = Has("m_bigeye") ? 4.5f : 1.9f;
                        Disk(pixels, size, x, 43, radius, Has("m_bigeye") ? Color.white : shade);
                        Disk(pixels, size, x + side, 43, Has("m_bigeye") ? 2.5f : 1.1f,
                            new Color(.04f, .15f, .17f));
                    }
                }
                Disk(pixels, size, 32, 45, 1.1f, seam);
                if (striking)
                {
                    Stroke(pixels, size, 32, 46, 32, 56, light, 2.3f);
                    Disk(pixels, size, 32, 57, 2f, shade);
                }
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 32 + side * 8;
                    Stroke(pixels, size, x, 41, x + side * 2, 49, shade, 2.5f);
                    Disk(pixels, size, x + side * 2, 49, shape == 2 ? 4.6f : 4.1f, Color.white);
                    Disk(pixels, size, x + side * 3, 49, 2.2f, shape == 2 ?
                        new Color(.94f,.24f,.24f) : new Color(.04f,.17f,.20f));
                    Disk(pixels, size, x + side * 3, 50, 1, Color.white);
                }
            }
            if (Has("a_eye"))
            {
                Disk(pixels,size,19,47,2.3f,new Color(.96f,.84f,.61f));
                Disk(pixels,size,45,47,2.3f,new Color(.96f,.84f,.61f));
                Disk(pixels,size,16,44,1.5f,new Color(.96f,.84f,.61f));
                Disk(pixels,size,48,44,1.5f,new Color(.96f,.84f,.61f));
            }
            if (Has("v_claw"))
            {
                Stroke(pixels,size,14,12,12,6,new Color(.90f,.90f,.73f),2);
                Stroke(pixels,size,50,12,52,6,new Color(.90f,.90f,.73f),2);
            }
            if (Has("m_beak"))
            {
                int mouth = shape == 0 ? 36 : 53;
                Stroke(pixels,size,30,mouth,32,mouth+6,new Color(.91f,.77f,.49f),2.6f);
                Stroke(pixels,size,34,mouth,32,mouth+6,new Color(.91f,.77f,.49f),2.6f);
            }
            else if (Has("v_jaw"))
            {
                int jaw = shape == 0 ? 39 : 55;
                Stroke(pixels,size,26,jaw,38,jaw,shade,2.3f);
                if (Has("v_fang"))
                {
                    Disk(pixels,size,28,jaw+2,1.7f,new Color(.91f,.93f,.74f));
                    Disk(pixels,size,36,jaw+2,1.7f,new Color(.91f,.93f,.74f));
                }
            }
            return SpriteFromPixels(pixels, size);
        }

        private Sprite MakeEnemySprite(int kind, Color body, int frame = 0)
        {
            const int size = CreatureCanvasSize;
            int archetype = new[] { 0, 4, 1, 2, 1, 3, 4, 0, 5, 6, 1, 7 }[kind];
            int gait = frame == 1 ? 4 : frame == 3 ? -4 : frame == 2 ? 2 : 0;
            bool attacking = frame == 4;
            var p = new Color[size * size];
            Color shade = Color.Lerp(body, Color.black, .54f);
            Color light = Color.Lerp(body, Color.white, .43f);
            Color seam = Color.Lerp(body, Color.black, .32f);
            switch (archetype)
            {
                case 0: // tidepool grazer: curled shrimp
                    Stroke(p, size, 18, 25, 8, 35 + gait, shade, 4);
                    Stroke(p, size, 8, 35 + gait, 6, 45 + gait, body, 3);
                    Ellipse(p, size, 33, 30, 19, 12, shade);
                    Ellipse(p, size, 34, 33, 17, 9, body);
                    for (int x = 24; x <= 43; x += 7) Stroke(p, size, x, 25, x + 3, 37, seam, 1.6f);
                    Stroke(p, size, 43, 38, 54, attacking ? 54 : 46 + gait, light, 2);
                    Stroke(p, size, 48, 38, 59, attacking ? 57 : 47 - gait, light, 2);
                    Disk(p, size, 18, 31, 2, light);
                    break;
                case 1: // armored tidepool hunter
                    DrawLegs(p, size, shade, body, 3, gait);
                    Ellipse(p, size, 32, 29, 21, 16, shade);
                    Ellipse(p, size, 32, 32, 18, 13, body);
                    Disk(p, size, 8, attacking ? 49 : 42 + gait, 7, body);
                    Disk(p, size, 56, attacking ? 49 : 42 - gait, 7, body);
                    Stroke(p, size, 8, attacking ? 51 : 44 + gait, 4, attacking ? 58 : 51 + gait, light, 2.3f);
                    Stroke(p, size, 56, attacking ? 51 : 44 - gait, 60, attacking ? 58 : 51 - gait, light, 2.3f);
                    Stroke(p, size, 22, 27, 32, 23, light, 2);
                    Stroke(p, size, 32, 23, 42, 27, light, 2);
                    Stroke(p, size, 20, 32, 28, 28, seam, 1.7f);
                    Stroke(p, size, 36, 28, 44, 32, seam, 1.7f);
                    break;
                case 2: // amber dune beetle
                    DrawLegs(p, size, shade, body, 2, gait);
                    Ellipse(p, size, 32, 29, 18, 20, shade);
                    Ellipse(p, size, 32, 31, 16, 17, body);
                    Stroke(p, size, 32, 16, 32, 44, seam, 2);
                    Stroke(p, size, 24, 45, 18, attacking ? 60 : 53 + gait, shade, 3);
                    Stroke(p, size, 40, 45, 46, attacking ? 60 : 53 - gait, shade, 3);
                    Disk(p, size, 25, 30, 2, light); Disk(p, size, 40, 30, 2, light);
                    break;
                case 3: // scorpion of the dry shelf
                    DrawLegs(p, size, shade, body, 3, gait);
                    Stroke(p, size, 42, 28, 52, attacking ? 24 : 17 + gait, shade, 5);
                    Stroke(p, size, 52, attacking ? 24 : 17 + gait, 46, attacking ? 48 : 8 + gait, body, 4);
                    Disk(p, size, 45, attacking ? 48 : 8 + gait, 4, light);
                    Ellipse(p, size, 30, 28, 17, 13, shade);
                    Ellipse(p, size, 29, 30, 15, 11, body);
                    Disk(p, size, 9, 42, 6, body); Disk(p, size, 51, 42, 6, body);
                    Stroke(p, size, 22, 29, 35, 24, seam, 2);
                    Stroke(p, size, 35, 24, 41, 29, light, 1.7f);
                    break;
                case 4: // icewater slug
                    Ellipse(p, size, 32, 26, 23, frame == 2 ? 11 : 12, shade);
                    Ellipse(p, size, 31, 30, 21, frame == 2 ? 10 : 11, body);
                    Ellipse(p, size, 31, 38, 17, 8, light);
                    Stroke(p, size, 20, 39, 17 + gait, attacking ? 58 : 53 + gait, shade, 3);
                    Stroke(p, size, 44, 39, 48 - gait, attacking ? 58 : 53 - gait, shade, 3);
                    Disk(p, size, 20, 29, 2.2f, light);
                    Disk(p, size, 42, 28, 2.2f, light);
                    break;
                case 5: // tusked ice hunter
                    DrawLegs(p, size, shade, body, 2, gait);
                    Stroke(p, size, 17, 37, 8, attacking ? 59 : 52 + gait, light, 4);
                    Stroke(p, size, 47, 37, 56, attacking ? 59 : 52 - gait, light, 4);
                    Ellipse(p, size, 32, 29, 22, 17, shade);
                    Ellipse(p, size, 32, 32, 19, 14, body);
                    Ellipse(p, size, 28, 39, 11, 5, light);
                    Stroke(p, size, 19, 29, 30, 23, light, 2);
                    Stroke(p, size, 30, 23, 44, 28, seam, 1.7f);
                    break;
                case 6: // kelp-stream fish
                    Stroke(p, size, 19, 28, 5, 43 + gait, shade, 7);
                    Stroke(p, size, 19, 28, 5, 18 + gait, body, 7);
                    Stroke(p, size, 27, 38, 30 + gait, 53, light, 4);
                    Ellipse(p, size, 36, 30, 21, 13, shade);
                    Ellipse(p, size, 37, 32, 18, 10, body);
                    Stroke(p, size, 36, 36, 50, 36, light, 2);
                    Disk(p, size, 27, 29, 2, light);
                    Stroke(p, size, 46, 27, attacking ? 58 : 53, attacking ? 32 : 27, seam, 1.7f);
                    break;
                default: // electric ray
                    Stroke(p, size, 32, 23, 32 + gait, 5, shade, 3);
                    Stroke(p, size, 31, 29, 6, attacking ? 55 : 45 + gait, shade, 8);
                    Stroke(p, size, 33, 29, 58, attacking ? 55 : 45 - gait, shade, 8);
                    Stroke(p, size, 31, 33, 8, attacking ? 53 : 43 + gait, body, 5);
                    Stroke(p, size, 33, 33, 56, attacking ? 53 : 43 - gait, body, 5);
                    Ellipse(p, size, 32, 29, 13, 15, shade);
                    Ellipse(p, size, 32, 32, 11, 12, body);
                    Disk(p, size, 16, attacking ? 49 : 40 + gait, 2, light);
                    Disk(p, size, 48, attacking ? 49 : 40 - gait, 2, light);
                    break;
            }
            DrawSpeciesDetails(p, size, kind, frame, body, shade, light, seam);
            Outline(p, size, new Color(.07f, .11f, .14f));
            DrawSpeciesFace(p, size, kind, frame, shade, light);
            return SpriteFromPixels(p, size);
        }

        private static void DrawSpeciesFace(Color[] p, int size, int kind, int frame, Color shade, Color light)
        {
            bool blink = frame == 2;
            Color dark = new Color(.08f, .15f, .17f);
            Color danger = new Color(.91f, .35f, .28f);
            switch (kind)
            {
                case 0: case 7: // 虾：靠头部的珠状复眼
                    if (blink) Stroke(p, size, 17, 39, 25, 39, dark, 1.8f);
                    else { Disk(p, size, 20, 40, 2.5f, dark); Disk(p, size, 30, 40, 2.5f, dark); }
                    Disk(p, size, 20, 41, 1, light);
                    break;
                case 1: case 6: // 螺：眼睛长在两根触角末端
                    if (blink)
                    {
                        Stroke(p, size, 14, 52, 20, 52, shade, 1.8f);
                        Stroke(p, size, 45, 52, 51, 52, shade, 1.8f);
                    }
                    else
                    {
                        Disk(p, size, 17, 53, 3, light); Disk(p, size, 48, 53, 3, light);
                        Disk(p, size, 18, 53, 1.8f, dark); Disk(p, size, 49, 53, 1.8f, dark);
                    }
                    break;
                case 2: case 4: case 10: // 蟹：甲壳上方的眼柄
                    Stroke(p, size, 24, 37, 23, 46, shade, 2.2f);
                    Stroke(p, size, 40, 37, 41, 46, shade, 2.2f);
                    if (blink)
                    {
                        Stroke(p, size, 19, 46, 27, 46, dark, 2);
                        Stroke(p, size, 37, 46, 45, 46, dark, 2);
                    }
                    else
                    {
                        Disk(p, size, 23, 46, 3.4f, light); Disk(p, size, 41, 46, 3.4f, light);
                        Disk(p, size, 24, 46, 1.7f, dark); Disk(p, size, 42, 46, 1.7f, dark);
                    }
                    Stroke(p, size, 27, 37, 36, 37, shade, 1.8f);
                    break;
                case 3: // 甲虫：小型黑复眼与硬质口器
                    Disk(p, size, 24, 43, 2.4f, dark); Disk(p, size, 40, 43, 2.4f, dark);
                    Stroke(p, size, 29, 43, 32, 48, shade, 2);
                    Stroke(p, size, 35, 43, 32, 48, shade, 2);
                    break;
                case 5: // 蝎：四枚密集的红眼
                    for (int x = 25; x <= 40; x += 5) Disk(p, size, x, 40 + x % 2, 1.8f, danger);
                    break;
                case 8: // 霜牙兽：狭长眼裂
                    Stroke(p, size, 20, 42, 28, 40, dark, 2.8f);
                    Stroke(p, size, 36, 40, 44, 42, dark, 2.8f);
                    Disk(p, size, 27, 41, 1.2f, danger);
                    Disk(p, size, 37, 41, 1.2f, danger);
                    break;
                case 9: // 鱼：单侧眼与鳃盖
                    if (blink) Stroke(p, size, 45, 38, 52, 38, dark, 2);
                    else { Disk(p, size, 48, 38, 3.3f, light); Disk(p, size, 49, 38, 1.8f, dark); }
                    Stroke(p, size, 43, 27, 43, 34, shade, 1.8f);
                    break;
                case 11: // 鳐：小眼与两侧鳃孔
                    Disk(p, size, 27, 36, 2.3f, light); Disk(p, size, 37, 36, 2.3f, light);
                    Disk(p, size, 27, 36, 1.2f, dark); Disk(p, size, 37, 36, 1.2f, dark);
                    for (int i = 0; i < 3; i++)
                    {
                        Disk(p, size, 25, 27 - i * 3, 1.3f, shade);
                        Disk(p, size, 39, 27 - i * 3, 1.3f, shade);
                    }
                    break;
            }
        }

        private static void DrawSpeciesDetails(Color[] p, int size, int kind, int frame,
            Color body, Color shade, Color light, Color seam)
        {
            int sway = frame == 1 ? 2 : frame == 3 ? -2 : 0;
            Color ivory = new Color(.94f, .89f, .70f);
            switch (kind)
            {
                case 0: // 苔背虾：苔丛沿背脊生长，尾扇分叉
                    for (int x = 25; x <= 43; x += 6)
                    {
                        Disk(p, size, x, 38, 3, new Color(.32f, .61f, .39f));
                        Stroke(p, size, x, 38, x - 2, 43 + sway, new Color(.66f, .82f, .45f), 1.7f);
                    }
                    Stroke(p, size, 7, 42 + sway, 2, 48 + sway, light, 2.4f);
                    Stroke(p, size, 7, 42 + sway, 10, 51 + sway, light, 2.4f);
                    break;
                case 1: // 腐叶螺：叶形背甲与叶脉
                    Ellipse(p, size, 31, 34, 15, 8, new Color(.37f, .58f, .27f));
                    Stroke(p, size, 17, 34, 43, 37, new Color(.75f, .86f, .43f), 2);
                    for (int x = 23; x <= 39; x += 8)
                        Stroke(p, size, x, 35, x + 4, 40, light, 1.5f);
                    Disk(p, size, 20, 27, 2, new Color(.88f, .70f, .42f));
                    Disk(p, size, 42, 28, 2, new Color(.88f, .70f, .42f));
                    break;
                case 2: // 藤钳蟹：藤蔓穿过甲面，钳缘有棘
                    Stroke(p, size, 19, 29, 31, 36, new Color(.26f, .58f, .31f), 3);
                    Stroke(p, size, 31, 36, 45, 31, new Color(.26f, .58f, .31f), 3);
                    Stroke(p, size, 25, 33, 22, 40, new Color(.65f, .81f, .40f), 1.8f);
                    Stroke(p, size, 37, 34, 41, 41, new Color(.65f, .81f, .40f), 1.8f);
                    Disk(p, size, 7, 47, 2, ivory); Disk(p, size, 57, 47, 2, ivory);
                    break;
                case 3: // 沙甲虫：分开的鞘翅与砂金斑点
                    Ellipse(p, size, 25, 31, 8, 13, new Color(.79f, .48f, .24f));
                    Ellipse(p, size, 39, 31, 8, 13, new Color(.88f, .60f, .27f));
                    Stroke(p, size, 32, 17, 32, 44, shade, 2.5f);
                    Disk(p, size, 23, 28, 2.2f, ivory); Disk(p, size, 42, 34, 2, ivory);
                    Stroke(p, size, 22, 47, 17, 55 + sway, shade, 2);
                    Stroke(p, size, 42, 47, 47, 55 - sway, shade, 2);
                    break;
                case 4: // 骨屑寄居蟹：不规则骨壳与螺旋裂纹
                    Ellipse(p, size, 34, 33, 15, 11, new Color(.69f, .59f, .44f));
                    Ellipse(p, size, 33, 35, 10, 7, new Color(.88f, .80f, .63f));
                    Stroke(p, size, 25, 34, 31, 39, seam, 2);
                    Stroke(p, size, 31, 39, 40, 36, seam, 2);
                    Stroke(p, size, 40, 36, 36, 31, seam, 2);
                    Disk(p, size, 36, 32, 2.4f, shade);
                    Stroke(p, size, 19, 29, 14, 40, ivory, 2.6f);
                    Stroke(p, size, 46, 30, 51, 39, ivory, 2.6f);
                    break;
                case 5: // 荒棘蝎：背部棘甲与节状尾刺
                    for (int x = 22; x <= 40; x += 6)
                    {
                        Stroke(p, size, x, 34, x - 2, 42, new Color(.95f, .73f, .43f), 2.5f);
                        Stroke(p, size, x, 23, x + 3, 28, shade, 1.8f);
                    }
                    Disk(p, size, 47, frame == 4 ? 49 : 10 + sway * 2, 2, new Color(.29f, .20f, .20f));
                    break;
                case 6: // 雪泥螺：冰脊和雪斑
                    for (int x = 19; x <= 45; x += 7)
                        Stroke(p, size, x, 35, x + 2, 43 + (x % 3), new Color(.80f, .96f, 1f), 2.7f);
                    Disk(p, size, 25, 29, 2.2f, Color.white);
                    Disk(p, size, 39, 31, 1.8f, Color.white);
                    break;
                case 7: // 冰骨虾：透明甲节和细长触须
                    for (int x = 25; x <= 45; x += 6)
                    {
                        Stroke(p, size, x, 25, x + 3, 37, new Color(.45f, .70f, .83f), 2);
                        Disk(p, size, x + 1, 36, 1.7f, Color.white);
                    }
                    Stroke(p, size, 47, 40, 58, 51 + sway, new Color(.87f, .97f, 1f), 1.8f);
                    Stroke(p, size, 52, 38, 61, 46 - sway, new Color(.87f, .97f, 1f), 1.8f);
                    break;
                case 8: // 霜牙兽：厚毛领和成对外露的獠牙
                    for (int x = 17; x <= 47; x += 6)
                        Stroke(p, size, x, 39, x + (x % 2 == 0 ? 2 : -2), 49, Color.white, 3);
                    Stroke(p, size, 23, 42, 19, 54, ivory, 3.2f);
                    Stroke(p, size, 41, 42, 45, 54, ivory, 3.2f);
                    Disk(p, size, 27, 28, 2, new Color(.41f, .63f, .76f));
                    break;
                case 9: // 海草鱼：海草纹、背鳍与鳃线
                    Stroke(p, size, 22, 37, 33, 45 + sway, new Color(.30f, .63f, .59f), 3);
                    Stroke(p, size, 33, 45 + sway, 43, 39, new Color(.30f, .63f, .59f), 3);
                    Stroke(p, size, 35, 28, 32, 36, new Color(.26f, .59f, .62f), 2);
                    Stroke(p, size, 40, 27, 38, 34, new Color(.26f, .59f, .62f), 2);
                    Stroke(p, size, 47, 30, 48, 35, light, 1.5f);
                    break;
                case 10: // 潮底寄居蟹：卷壳、附着海藻和不对称的大钳
                    Ellipse(p, size, 37, 32, 15, 11, new Color(.32f, .52f, .63f));
                    Ellipse(p, size, 36, 34, 10, 7, new Color(.61f, .80f, .79f));
                    Stroke(p, size, 29, 35, 35, 39, seam, 2);
                    Stroke(p, size, 35, 39, 43, 35, seam, 2);
                    Stroke(p, size, 43, 35, 39, 30, seam, 2);
                    Disk(p, size, 39, 32, 2.4f, shade);
                    Disk(p, size, 56, frame == 4 ? 50 : 43 - sway * 2, 8, body);
                    Stroke(p, size, 54, 47, 61, 55, light, 2.5f);
                    for (int x = 28; x <= 40; x += 6)
                        Stroke(p, size, x, 40, x - 2, 45 + sway, new Color(.37f, .73f, .56f), 1.7f);
                    break;
                case 11: // 电鳐：翼面放电纹与发光边缘
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int x = 32 + side * 17;
                        Stroke(p, size, 32 + side * 6, 36, x, 39 + sway, new Color(.95f, .79f, 1f), 2.3f);
                        Stroke(p, size, x, 39 + sway, x + side * 5, 45 + sway, new Color(.95f, .79f, 1f), 2.3f);
                        Disk(p, size, x + side * 7, 44 + sway, 2.2f, new Color(1f, .91f, 1f));
                    }
                    Stroke(p, size, 29, 19, 35, 19, new Color(.95f, .79f, 1f), 2);
                    break;
            }
        }

        private Sprite MakeFoodSprite(bool fruit)
        {
            const int size = 64;
            var p = new Color[size * size];
            if (fruit)
            {
                var skin = new Color(.97f, .72f, .24f);
                var shade = new Color(.62f, .36f, .18f);
                Ellipse(p, size, 25, 29, 12, 15, shade);
                Ellipse(p, size, 38, 29, 13, 16, shade);
                Ellipse(p, size, 25, 32, 11, 13, skin);
                Ellipse(p, size, 38, 32, 12, 14, skin);
                Stroke(p, size, 31, 42, 33, 51, shade, 3);
                Stroke(p, size, 32, 45, 21, 48, new Color(.35f,.70f,.37f), 4);
                Stroke(p, size, 33, 45, 44, 49, new Color(.42f,.79f,.42f), 4);
                Ellipse(p, size, 22, 38, 5, 3, new Color(1f,.91f,.58f));
                Disk(p, size, 41, 28, 2, new Color(.96f,.54f,.24f));
            }
            else
            {
                var flesh = new Color(.84f, .31f, .36f);
                var shade = new Color(.40f, .19f, .24f);
                Ellipse(p, size, 25, 29, 14, 12, shade);
                Ellipse(p, size, 39, 31, 13, 14, shade);
                Ellipse(p, size, 25, 32, 12, 10, flesh);
                Ellipse(p, size, 38, 34, 12, 12, flesh);
                Stroke(p, size, 41, 39, 51, 49, new Color(.92f,.82f,.65f), 3.5f);
                Disk(p, size, 51, 49, 4, new Color(.92f,.82f,.65f));
                Stroke(p, size, 18, 35, 32, 40, new Color(1f,.57f,.51f), 2.5f);
                Disk(p, size, 24, 25, 2, new Color(1f,.69f,.58f));
            }
            Outline(p, size, new Color(.15f,.17f,.18f));
            return SpriteFromPixels(p, size);
        }

        private Sprite MakeScenerySprite(int biome, int variant)
        {
            const int size = 64;
            var p = new Color[size * size];
            if (biome == 0)
            {
                Color leaf = new Color(.29f,.58f,.29f), bright = new Color(.48f,.72f,.34f);
                if (variant == 0) // broad-leaf tree
                {
                    Stroke(p,size,32,10,32,38,new Color(.38f,.26f,.15f),5);
                    Disk(p,size,23,43,13,leaf); Disk(p,size,39,45,14,leaf);
                    Disk(p,size,31,51,13,bright);
                    Disk(p,size,21,43,4,new Color(.60f,.79f,.38f));
                }
                else if (variant == 1) // fern
                {
                    Stroke(p,size,32,13,32,49,new Color(.31f,.52f,.28f),2);
                    for(int i=0;i<4;i++)
                    {
                        Stroke(p,size,32,22+i*7,17-i,32+i*3,leaf,3);
                        Stroke(p,size,32,22+i*7,47+i,32+i*3,bright,3);
                    }
                }
                else if (variant == 2) // fallen log
                {
                    Stroke(p,size,10,28,53,35,new Color(.32f,.22f,.15f),8);
                    Stroke(p,size,12,32,51,39,new Color(.55f,.36f,.21f),5);
                    Disk(p,size,50,38,5,new Color(.72f,.48f,.29f));
                }
                else // fungi and leaf litter
                {
                    Stroke(p,size,20,17,20,31,new Color(.83f,.76f,.53f),3);
                    Stroke(p,size,44,16,44,29,new Color(.83f,.76f,.53f),3);
                    Ellipse(p,size,20,33,10,5,new Color(.79f,.41f,.28f));
                    Ellipse(p,size,44,31,8,5,new Color(.92f,.67f,.32f));
                    Disk(p,size,18,34,1.6f,Color.white);
                }
            }
            else if (biome == 1)
            {
                if (variant == 0) // cactus
                {
                    Stroke(p,size,32,10,32,52,new Color(.27f,.47f,.29f),7);
                    Stroke(p,size,32,34,18,33,new Color(.31f,.52f,.30f),5);
                    Stroke(p,size,18,33,18,44,new Color(.31f,.52f,.30f),5);
                    Stroke(p,size,32,27,46,27,new Color(.31f,.52f,.30f),5);
                    Stroke(p,size,46,27,46,39,new Color(.31f,.52f,.30f),5);
                    Stroke(p,size,31,15,31,48,new Color(.52f,.66f,.37f),1.5f);
                }
                else if (variant == 1) // layered stone
                {
                    Ellipse(p,size,31,23,20,12,new Color(.38f,.32f,.27f));
                    Ellipse(p,size,31,27,18,10,new Color(.69f,.58f,.42f));
                    Stroke(p,size,18,28,42,31,new Color(.85f,.72f,.52f),2);
                }
                else if (variant == 2) // bleached rib bones
                {
                    Stroke(p,size,10,24,51,34,new Color(.85f,.78f,.60f),3);
                    for(int i=0;i<4;i++) Stroke(p,size,18+i*8,26+i*2,22+i*8,37+i*2,new Color(.72f,.66f,.54f),2);
                    Disk(p,size,11,24,4,new Color(.91f,.84f,.67f));
                }
                else // desert scrub
                {
                    for(int i=0;i<5;i++) Stroke(p,size,32,14,16+i*8,29+i%2*7,new Color(.54f,.54f,.29f),2);
                    Disk(p,size,27,21,3,new Color(.71f,.62f,.33f));
                }
            }
            else if (biome == 2)
            {
                if (variant == 0) // snow fir
                {
                    Stroke(p,size,32,8,32,39,new Color(.33f,.43f,.43f),4);
                    for(int i=0;i<4;i++)
                    {
                        float y=25+i*9;
                        Stroke(p,size,32,y,16-i*2,y+10,new Color(.26f,.48f,.49f),5);
                        Stroke(p,size,32,y,48+i*2,y+10,new Color(.26f,.48f,.49f),5);
                    }
                    Stroke(p,size,23,50,42,50,new Color(.85f,.94f,.92f),3);
                }
                else if (variant == 1) // crystal cluster
                {
                    Stroke(p,size,22,14,24,47,new Color(.58f,.79f,.88f),6);
                    Stroke(p,size,36,12,39,52,new Color(.75f,.92f,.94f),7);
                    Stroke(p,size,45,17,44,39,new Color(.47f,.69f,.83f),4);
                    Disk(p,size,30,17,3,Color.white);
                }
                else if (variant == 2) // ice rock
                {
                    Ellipse(p,size,31,25,20,12,new Color(.43f,.59f,.67f));
                    Ellipse(p,size,28,30,17,9,new Color(.78f,.89f,.89f));
                    Stroke(p,size,20,29,45,29,Color.white,2);
                }
                else // frost grass
                {
                    for(int i=0;i<5;i++) Stroke(p,size,32,13,15+i*8,37+i%2*4,new Color(.68f,.83f,.80f),2);
                    Disk(p,size,26,20,2,Color.white);
                }
            }
            else
            {
                if (variant == 0) // coral
                {
                    Color coral=new Color(.88f,.46f,.47f);
                    Stroke(p,size,32,11,32,47,coral,5);
                    Stroke(p,size,32,26,16,42,coral,4);
                    Stroke(p,size,32,32,49,49,coral,4);
                    Stroke(p,size,16,42,12,53,new Color(1f,.66f,.58f),3);
                }
                else if (variant == 1) // kelp
                {
                    for(int i=0;i<3;i++)
                    {
                        int x=20+i*12;
                        Stroke(p,size,x,8,x-3,48,new Color(.23f,.62f,.48f),3);
                        Stroke(p,size,x-3,29,x+5,39,new Color(.39f,.79f,.54f),4);
                    }
                }
                else if (variant == 2) // sea anemone
                {
                    Ellipse(p,size,32,17,14,7,new Color(.44f,.46f,.68f));
                    for(int i=0;i<7;i++)
                        Stroke(p,size,20+i*4,21,15+i*5,41+(i%2)*8,new Color(.72f,.50f,.77f),2.5f);
                }
                else // shell and sea stone
                {
                    Ellipse(p,size,30,24,18,12,new Color(.28f,.50f,.56f));
                    Ellipse(p,size,29,28,15,8,new Color(.53f,.72f,.67f));
                    for(int i=0;i<4;i++) Stroke(p,size,19+i*7,28,25+i*5,34,new Color(.77f,.84f,.70f),1.4f);
                }
            }
            Outline(p,size,new Color(.08f,.16f,.17f));
            return SpriteFromPixels(p,size);
        }

        private static void DrawLegs(Color[] p, int size, Color shade, Color body, int pairs, int gait = 0)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < pairs; i++)
                {
                    float rootX = 32 + side * (14 + i * 2);
                    float kneeX = 32 + side * (23 + i);
                    int step = side * (i % 2 == 0 ? gait : -gait);
                    Stroke(p, size, rootX, 24 + i * 6, kneeX, 20 + i * 4 + step, shade, 2.7f);
                    Stroke(p, size, kneeX, 20 + i * 4 + step,
                        kneeX + side * 4, 12 + i * 4 + step, body, 2.2f);
                }
        }
        private static void Ellipse(Color[] p, int size, int cx, int cy, int rx, int ry, Color color)
        {
            if (size == CreatureCanvasSize) { cx += CreatureCanvasPadding; cy += CreatureCanvasPadding; }
            for (int y = Mathf.Max(0, cy - ry); y <= Mathf.Min(size - 1, cy + ry); y++)
                for (int x = Mathf.Max(0, cx - rx); x <= Mathf.Min(size - 1, cx + rx); x++)
                {
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                    if (dx * dx + dy * dy <= 1) p[y * size + x] = color;
                }
        }
        private static void Outline(Color[] p, int size, Color color)
        {
            var original = (Color[])p.Clone();
            for (int y = 1; y < size - 1; y++) for (int x = 1; x < size - 1; x++)
            {
                if (original[y * size + x].a > .01f) continue;
                bool edge = false;
                for (int oy = -2; oy <= 2 && !edge; oy++) for (int ox = -2; ox <= 2; ox++)
                    if (x + ox >= 0 && x + ox < size && y + oy >= 0 && y + oy < size &&
                        original[(y + oy) * size + x + ox].a > .01f) { edge = true; break; }
                if (edge) p[y * size + x] = color;
            }
        }
        private static Sprite SpriteFromPixels(Color[] pixels, int size)
        {
            if (size == CreatureCanvasSize)
            {
                int left = size, right = -1, bottom = size, top = -1;
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                    if (pixels[y * size + x].a > .01f)
                    {
                        left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                        bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                    }
                if (right >= left)
                {
                    const int clearBorder = 4;
                    left = Mathf.Max(0, left - clearBorder); right = Mathf.Min(size - 1, right + clearBorder);
                    bottom = Mathf.Max(0, bottom - clearBorder); top = Mathf.Min(size - 1, top + clearBorder);
                    int width = right - left + 1, height = top - bottom + 1;
                    var trimmed = new Color[width * height];
                    for (int y = 0; y < height; y++)
                        Array.Copy(pixels, (y + bottom) * size + left, trimmed, y * width, width);
                    var cropped = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    cropped.filterMode = FilterMode.Point;
                    cropped.wrapMode = TextureWrapMode.Clamp;
                    cropped.SetPixels(trimmed); cropped.Apply();
                    // Keep every animation frame anchored to the original logical centre.
                    var pivot = new Vector2((size * .5f - left) / width, (size * .5f - bottom) / height);
                    return Sprite.Create(cropped, new Rect(0, 0, width, height), pivot, 64);
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(pixels); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 64);
        }
        private static bool HasClearSpriteBorder(Sprite sprite)
        {
            var texture = sprite.texture;
            for (int x = 0; x < texture.width; x++)
                if (texture.GetPixel(x, 0).a > .01f ||
                    texture.GetPixel(x, texture.height - 1).a > .01f) return false;
            for (int y = 0; y < texture.height; y++)
                if (texture.GetPixel(0, y).a > .01f ||
                    texture.GetPixel(texture.width - 1, y).a > .01f) return false;
            return true;
        }
        private static void Disk(Color[] pixels, int width, float cx, float cy, float radius, Color color)
        {
            if (width == CreatureCanvasSize) { cx += CreatureCanvasPadding; cy += CreatureCanvasPadding; }
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius)), maxX = Mathf.Min(width - 1, Mathf.CeilToInt(cx + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius)), maxY = Mathf.Min(width - 1, Mathf.CeilToInt(cy + radius));
            for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) pixels[y * width + x] = color;
        }
        private static void Stroke(Color[] pixels, int width, float x1, float y1, float x2, float y2, Color color, float thickness)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(x1, y1), new Vector2(x2, y2)) * 2);
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0 : (float)i / steps;
                Disk(pixels, width, Mathf.Lerp(x1, x2, t), Mathf.Lerp(y1, y2, t), thickness, color);
            }
        }

        private void Emit(Vector2 point, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var obj = MakeSpriteObject("Particle", sprites["spark"], point, 8, UnityEngine.Random.Range(.09f, .22f));
                obj.GetComponent<SpriteRenderer>().color = color;
                sparks.Add(new Spark { Object = obj, Velocity = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(1.5f, 4f), Life = UnityEngine.Random.Range(.22f, .6f) });
            }
        }
        private void UpdateSparks(float dt)
        {
            foreach (var spark in sparks.ToArray())
            {
                spark.Life -= dt;
                if (spark.Life <= 0) { sparks.Remove(spark); Destroy(spark.Object); continue; }
                spark.Object.transform.position += (Vector3)(spark.Velocity * dt);
                spark.Velocity *= 1 - dt * 2;
                var render = spark.Object.GetComponent<SpriteRenderer>();
                var color = render.color; color.a = Mathf.Clamp01(spark.Life * 3); render.color = color;
            }
        }

        private void ShowAttackArc(float reach)
        {
            var obj = MakeSpriteObject("Attack sweep", sprites["attackArc"], playerPosition, 7, reach);
            obj.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90);
            sparks.Add(new Spark { Object = obj, Velocity = Vector2.zero, Life = .28f });
        }

        private void CreateInkCloud(Vector2 point)
        {
            bool grasp = unlocked.Contains("m_smoke_grasp");
            bool blacktide = unlocked.Contains("m_blacktide");
            var obj = MakeSpriteObject("Ink cloud", sprites["ink"], point, 2, blacktide ? 5.2f : grasp ? 4.2f : 3.2f);
            obj.GetComponent<SpriteRenderer>().color = new Color(.65f, .45f, .93f, .55f);
            inkClouds.Add(new InkCloud { Object = obj, Position = point, Life = blacktide ? 4f : 2.5f });
            Notify(grasp ? "缠身墨雾：减速并侵蚀追兵" : "墨雾使追兵减速", 1.8f);
        }

        private void UpdateInk(float dt)
        {
            foreach (var cloud in inkClouds.ToArray())
            {
                cloud.Life -= dt;
                if (cloud.Life <= 0) { inkClouds.Remove(cloud); Destroy(cloud.Object); continue; }
                bool grasp = unlocked.Contains("m_smoke_grasp");
                foreach (var enemy in enemies)
                    if (Vector2.Distance(enemy.Position, cloud.Position) <
                        (unlocked.Contains("m_blacktide") ? 2.8f : grasp ? 2.2f : 1.65f))
                    {
                        enemy.InkSlowTime = Mathf.Max(enemy.InkSlowTime, .2f);
                        if (grasp) enemy.Hp -= (unlocked.Contains("m_blacktide") ? 7f : 4f) * dt +
                            enemy.PoisonStacks * 1.2f * dt;
                    }
                var renderer = cloud.Object.GetComponent<SpriteRenderer>();
                var color = renderer.color; color.a = .55f * Mathf.Clamp01(cloud.Life / 1.2f); renderer.color = color;
            }
        }

        private void FireShockwave()
        {
            Vector2 point = playerPosition + direction * 1.1f;
            var obj = MakeSpriteObject("Pistol shrimp shockwave", sprites["shock"], point, 7, .62f);
            shockwaves.Add(new Shockwave { Object = obj, Position = point, Direction = direction, Life = .58f });
            Emit(point, new Color(.50f, .85f, 1f), 8);
        }

        private void UpdateShockwaves(float dt)
        {
            foreach (var wave in shockwaves.ToArray())
            {
                wave.Life -= dt;
                wave.Position += wave.Direction * 11f * dt;
                wave.Object.transform.position = wave.Position;
                Enemy hit = enemies.FirstOrDefault(enemy => Vector2.Distance(enemy.Position, wave.Position) < .38f + enemy.VisualScale * .35f);
                if (hit != null)
                {
                    hit.Hp -= Mathf.Max(5, attack * .7f - hit.Armor);
                    hit.Flash = .2f;
                    hit.Position += wave.Direction * .7f;
                    hit.StaggerTime = .25f;
                    hasHit = true;
                    Emit(hit.Position, new Color(.48f, .84f, 1f), 13);
                    if (hit.Hp <= 0) { Kill(hit); if (screen != Screen.Playing) return; }
                }
                if (wave.Life <= 0 || hit != null)
                {
                    shockwaves.Remove(wave); Destroy(wave.Object);
                }
            }
        }

        private void Create2DCanvas()
        {
            var canvasObject = GameObject.Find("Game UI · 2D Canvas");
            if (canvasObject == null)
                canvasObject = new GameObject("Game UI · 2D Canvas", typeof(Canvas),
                    typeof(CanvasScaler), typeof(GraphicRaycaster));
            uiCanvas = canvasObject.GetComponent<Canvas>();
            if (uiCanvas == null) uiCanvas = canvasObject.AddComponent<Canvas>();
            if (canvasObject.GetComponent<GraphicRaycaster>() == null)
                canvasObject.AddComponent<GraphicRaycaster>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            uiCanvas.worldCamera = worldCamera;
            uiCanvas.planeDistance = 1f;
            uiCanvas.sortingOrder = 100;
            uiCanvas.pixelPerfect = true;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (EventSystem.current == null)
                new GameObject("UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            uiRoot = new GameObject("1280 × 720 Layout", typeof(RectTransform))
                .GetComponent<RectTransform>();
            uiRoot.SetParent(uiCanvas.transform, false);
            uiRoot.anchorMin = uiRoot.anchorMax = new Vector2(.5f, .5f);
            uiRoot.pivot = new Vector2(.5f, .5f);
            uiRoot.sizeDelta = new Vector2(1280, 720);
            uiRoot.anchoredPosition = Vector2.zero;
            uiParent = uiRoot;
            uiViewport = new GameObject("Gene Tree Viewport", typeof(RectTransform),
                typeof(RectMask2D)).GetComponent<RectTransform>();
            uiViewport.SetParent(uiRoot, false);
            SetUiRect(uiViewport, new Rect(73, 145, 1135, 501));
            uiScrollContent = new GameObject("Gene Tree Content", typeof(RectTransform))
                .GetComponent<RectTransform>();
            uiScrollContent.SetParent(uiViewport, false);
            uiScrollContent.anchorMin = uiScrollContent.anchorMax = new Vector2(0, 1);
            uiScrollContent.pivot = new Vector2(0, 1);
            uiViewport.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (uiCanvas == null || font == null) return;
            EnsureStyles();
            uiCanvas.GetComponent<CanvasScaler>().scaleFactor = Mathf.Min(
                UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
            usedImages = usedTexts = usedButtons = 0;
            uiParent = uiRoot;
            uiViewport.gameObject.SetActive(screen == Screen.Evolution);
            if (screen == Screen.Title) DrawTitle();
            else if (screen == Screen.GeneBank) DrawGeneBank();
            else if (screen == Screen.Result) DrawResult();
            else
            {
                if (screen == Screen.Playing) { DrawHUD(); DrawFloatingLabels(); }
                if (screen == Screen.Evolution) DrawEvolution();
                if (screen == Screen.Choice) DrawChoice();
                if (screen == Screen.EcologyChoice) DrawEcologyChoice();
                if (screen == Screen.Pause) DrawPause();
            }
            for (int i = usedImages; i < uiImages.Count; i++) uiImages[i].gameObject.SetActive(false);
            for (int i = usedTexts; i < uiTexts.Count; i++) uiTexts[i].gameObject.SetActive(false);
            for (int i = usedButtons; i < uiButtons.Count; i++) uiButtons[i].gameObject.SetActive(false);
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            label = NewStyle(19, new Color(.94f, .93f, .84f), FontStyle.Normal);
            small = NewStyle(16, new Color(.82f, .88f, .83f), FontStyle.Normal);
            tiny = NewStyle(14, new Color(.70f, .77f, .72f), FontStyle.Normal);
            enemyName = NewStyle(14, new Color(.96f, .95f, .83f), FontStyle.Bold);
            enemyName.wordWrap = false;
            enemyName.alignment = TextAnchor.MiddleCenter;
            enemyName.padding = new RectOffset(2, 2, 2, 2);
            muted = NewStyle(17, new Color(.62f, .72f, .70f), FontStyle.Normal);
            heading = NewStyle(34, new Color(1f, .95f, .78f), FontStyle.Bold);
            title = NewStyle(64, new Color(1f, .95f, .76f), FontStyle.Bold);
            button = NewStyle(19, Color.white, FontStyle.Bold);
            button.alignment = TextAnchor.MiddleCenter;
            button.normal.background = null; button.hover.background = null; button.active.background = null;
            button.normal.textColor = Color.white; button.hover.textColor = Color.white; button.active.textColor = Color.white;
        }
        private GUIStyle NewStyle(int size, Color color, FontStyle weight)
        {
            return new GUIStyle { font = font, fontSize = size, fontStyle = weight,
                normal = { textColor = color }, wordWrap = true, richText = false };
        }
        private void Fill(Rect rect, Color color)
        {
            var image = AcquireImage(rect);
            image.sprite = null;
            image.color = color;
            image.preserveAspect = false;
        }
        private void Panel(Rect rect)
        {
            Fill(new Rect(rect.x + 5, rect.y + 7, rect.width, rect.height), new Color(0, 0, 0, .35f));
            Fill(rect, new Color(.045f, .10f, .11f, .97f));
            Border(rect, new Color(.34f, .55f, .49f, .9f), 2);
            Fill(new Rect(rect.x + 13, rect.y + 11, rect.width - 26, 2), new Color(.30f, .49f, .43f, .6f));
            Fill(new Rect(rect.x + 13, rect.y + rect.height - 13, rect.width - 26, 1), new Color(.30f, .49f, .43f, .42f));
            Fill(new Rect(rect.x + 11, rect.y + 11, 8, 8), new Color(.75f, .65f, .41f));
            Fill(new Rect(rect.x + rect.width - 19, rect.y + 11, 8, 8), new Color(.75f, .65f, .41f));
        }
        private bool ActionButton(Rect rect, string text, Color color)
        {
            Fill(new Rect(rect.x + 3, rect.y + 4, rect.width, rect.height), new Color(0, 0, 0, .4f));
            var uiButton = AcquireButton(rect);
            var background = uiButton.GetComponent<Image>();
            background.color = Color.white;
            var colors = uiButton.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, .16f);
            colors.pressedColor = Color.Lerp(color, Color.black, .18f);
            colors.selectedColor = color;
            colors.fadeDuration = .08f;
            uiButton.colors = colors;
            string action = rect.x + ":" + rect.y + ":" + text;
            uiButton.onClick.RemoveAllListeners();
            uiButton.onClick.AddListener(() => queuedUiAction = action);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, 3), new Color(1f, 1f, 1f, .24f));
            Border(rect, Color.Lerp(color, Color.white, .35f), 2);
            Text(rect, text, button);
            if (queuedUiAction != action) return false;
            queuedUiAction = null;
            return true;
        }
        private void Border(Rect rect, Color color, float thickness)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }
        private void SpriteArt(Rect rect, string spriteId, Color tint)
        {
            if (!sprites.ContainsKey(spriteId)) return;
            var image = AcquireImage(rect);
            image.sprite = sprites[spriteId];
            image.color = tint;
            image.preserveAspect = true;
        }
        private void Keycap(float x, float y, string key, string action, float width = 114)
        {
            Fill(new Rect(x, y, 34, 27), new Color(.15f, .27f, .26f, .95f));
            Border(new Rect(x, y, 34, 27), new Color(.42f, .63f, .53f), 1);
            var keyStyle = new GUIStyle(tiny) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            Text(new Rect(x, y, 34, 27), key, keyStyle);
            Text(new Rect(x + 42, y + 3, width - 42, 24), action, tiny);
        }
        private void Text(Rect rect, string value, GUIStyle style)
        {
            var text = AcquireText(rect);
            text.text = value;
            text.font = font;
            text.fontSize = style.fontSize;
            text.fontStyle = style.fontStyle;
            text.color = style.normal.textColor;
            text.alignment = style.alignment;
            text.horizontalOverflow = style.wordWrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
        private static void SetUiRect(RectTransform target, Rect rect)
        {
            target.anchorMin = target.anchorMax = new Vector2(0, 1);
            target.pivot = new Vector2(0, 1);
            target.anchoredPosition = new Vector2(rect.x, -rect.y);
            target.sizeDelta = new Vector2(rect.width, rect.height);
        }
        private Image AcquireImage(Rect rect)
        {
            if (usedImages == uiImages.Count)
            {
                var obj = new GameObject("2D Panel Image", typeof(RectTransform), typeof(Image));
                var image = obj.GetComponent<Image>();
                image.raycastTarget = false;
                uiImages.Add(image);
            }
            var result = uiImages[usedImages++];
            if (result.transform.parent != uiParent) result.transform.SetParent(uiParent, false);
            result.gameObject.SetActive(true);
            SetUiRect(result.rectTransform, rect);
            result.transform.SetAsLastSibling();
            return result;
        }
        private UiText AcquireText(Rect rect)
        {
            if (usedTexts == uiTexts.Count)
            {
                var obj = new GameObject("2D Canvas Text", typeof(RectTransform), typeof(UiText));
                var text = obj.GetComponent<UiText>();
                text.raycastTarget = false;
                uiTexts.Add(text);
            }
            var result = uiTexts[usedTexts++];
            if (result.transform.parent != uiParent) result.transform.SetParent(uiParent, false);
            result.gameObject.SetActive(true);
            SetUiRect(result.rectTransform, rect);
            result.transform.SetAsLastSibling();
            return result;
        }
        private Button AcquireButton(Rect rect)
        {
            if (usedButtons == uiButtons.Count)
            {
                var obj = new GameObject("2D Canvas Button", typeof(RectTransform),
                    typeof(Image), typeof(Button));
                var button = obj.GetComponent<Button>();
                button.targetGraphic = obj.GetComponent<Image>();
                uiButtons.Add(button);
            }
            var result = uiButtons[usedButtons++];
            if (result.transform.parent != uiParent) result.transform.SetParent(uiParent, false);
            result.gameObject.SetActive(true);
            SetUiRect((RectTransform)result.transform, rect);
            result.transform.SetAsLastSibling();
            return result;
        }
        private void BeginCanvasScrollView(Rect viewport, float contentHeight)
        {
            uiViewport.SetAsLastSibling();
            SetUiRect(uiViewport, viewport);
            float scale = uiCanvas.GetComponent<CanvasScaler>().scaleFactor;
            float offsetX = (UnityEngine.Screen.width - 1280 * scale) * .5f;
            float offsetY = (UnityEngine.Screen.height - 720 * scale) * .5f;
            var mouse = new Vector2(Input.mousePosition.x,
                UnityEngine.Screen.height - Input.mousePosition.y);
            var viewportOnScreen = new Rect(offsetX + viewport.x * scale,
                offsetY + viewport.y * scale, viewport.width * scale, viewport.height * scale);
            if (viewportOnScreen.Contains(mouse))
                evolutionScroll.y -= Input.mouseScrollDelta.y * 42f;
            evolutionScroll.y = Mathf.Clamp(evolutionScroll.y, 0,
                Mathf.Max(0, contentHeight - viewport.height));
            uiScrollContent.sizeDelta = new Vector2(1110, contentHeight);
            uiScrollContent.anchoredPosition = new Vector2(0, evolutionScroll.y);
            uiParent = uiScrollContent;
        }
        private void EndCanvasScrollView() => uiParent = uiRoot;
        private void Bar(Rect rect, float value, Color color)
        {
            Fill(rect, new Color(.11f, .20f, .21f, .98f));
            Fill(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * Mathf.Clamp01(value), rect.height - 4), color);
            Border(rect, new Color(.37f, .50f, .45f, .75f), 1);
        }

        private void DrawTitle()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.012f, .035f, .045f, .89f));
            Fill(new Rect(0, 0, 1280, 9), new Color(.61f, .48f, .28f));
            Panel(new Rect(72, 60, 1136, 604));
            Fill(new Rect(798, 83, 1, 558), new Color(.43f, .59f, .50f, .72f));
            Text(new Rect(122, 104, 630, 35), "潮汐生态记录  /  UNITY 试玩版", small);
            Text(new Rect(118, 160, 650, 91), "蟹化进化 2", title);
            Fill(new Rect(122, 264, 96, 5), new Color(.85f, .68f, .39f));
            Text(new Rect(122, 290, 618, 84), "无壳的软体幼体被潮水推上岸。鱼群逃向深水，\n寄居蟹争食；你会长出潮鳍，还是第一只钳？", label);
            Text(new Rect(122, 384, 616, 30), "五分钟后潮汐来临：击败顶级掠食者，或活到退潮。", small);
            Fill(new Rect(122, 437, 620, 1), new Color(.42f, .58f, .49f, .65f));
            Keycap(122, 456, "W", "移动", 112);
            Keycap(243, 456, "J", "攻击", 112);
            Keycap(364, 456, "⇧", "冲刺", 112);
            Keycap(485, 456, "Q", "流派技", 120);
            Keycap(610, 456, "E", "切换技能", 120);
            Text(new Rect(122, 499, 620, 27), "Tab 查看谱系  ·  22 秒后选择潮线适应  ·  靠近食物自动进食", tiny);
            if (ActionButton(new Rect(122, 557, 270, 58), "开始这次演化", new Color(.22f, .49f, .38f))) StartRun();
            if (ActionButton(new Rect(412, 557, 197, 58), "查看基因库", new Color(.27f, .36f, .40f))) screen = Screen.GeneBank;
            Fill(new Rect(826, 110, 352, 414), new Color(.08f, .18f, .19f, .9f));
            Border(new Rect(826, 110, 352, 414), new Color(.37f, .55f, .47f), 1);
            Text(new Rect(852, 132, 290, 27), "本次旅程", small);
            SpriteArt(new Rect(874, 164, 256, 245), "player", new Color(1f, 1f, 1f, .96f));
            Fill(new Rect(852, 427, 300, 1), new Color(.50f, .60f, .47f, .65f));
            Text(new Rect(852, 446, 295, 57), "从软体幼体开始\n潮鳍、甲壳或其他生存路线", small);
            Text(new Rect(835, 557, 321, 55), "吃下什么，就得承担什么。", muted);
        }

        private string CurrentFormName()
        {
            if (crab >= 10) return "完全蟹化";
            if (crab >= 5) return "初阶蟹化";
            if (unlocked.Contains("a_claw1") || unlocked.Contains("a_reefclaw")) return "初生甲壳";
            if (zeroBonus) return "原初觉醒";
            if (unlocked.Contains("m_tidefin")) return "潮鳍软体";
            if (unlocked.Contains("m_tent")) return "触手软体";
            if (unlocked.Contains("v_spine")) return "脊椎异化";
            return crab > 0 ? "甲壳萌芽" : "软体幼体";
        }

        private void DrawHUD()
        {
            DrawEnemyBars();
            Panel(new Rect(22, 18, 350, 190));
            Text(new Rect(44, 34, 304, 24), "LV " + level + "  ·  构筑 " + CurrentBuildStyle(), tiny);
            Text(new Rect(42, 60, 316, 42), CurrentFormName(), heading);
            Text(new Rect(44, 107, 302, 24), "生命     " + Mathf.CeilToInt(hp) + " / " + Mathf.CeilToInt(maxHp), small);
            Bar(new Rect(44, 133, 306, 15), hp / maxHp, new Color(.86f, .37f, .38f));
            Text(new Rect(44, 156, 306, 23), "进化 " + Mathf.FloorToInt(evoPoints) + "   ·   蟹化 " + crab + "/15", tiny);
            Bar(new Rect(44, 181, 306, 7), xp / xpTarget, new Color(.59f, .83f, .60f));

            Panel(new Rect(969, 18, 289, 234));
            Text(new Rect(991, 34, 244, 25), "当前生态区", tiny);
            Text(new Rect(990, 64, 244, 39), CrabData.Biomes[BiomeAt(playerPosition)], heading);
            Text(new Rect(991, 110, 246, 25), boss == null ? "距潮汐 " + Mathf.CeilToInt(Mathf.Max(0, 300f - elapsed)) + " 秒" :
                "退潮还有 " + Mathf.CeilToInt(Mathf.Max(0, 75f - bossSurvival)) + " 秒", small);
            Bar(new Rect(991, 140, 245, 11), boss == null ? elapsed / 300f : bossSurvival / 75f, new Color(.86f, .68f, .38f));
            Text(new Rect(991, 163, 245, 23), "猎食气味  " + Mathf.CeilToInt(scent), small);
            Bar(new Rect(991, 189, 245, 10), scent / 100f, new Color(.88f, .48f, .36f));
            int waterDepth = WaterDepthAt(playerPosition);
            string waterStatus = diveTime > 0 ? "潜游 · 暂时脱离索敌" :
                waterDepth == 0 ? "潮滩 · 可退守" :
                waterDepth == 1 ? "浅水 · " + (unlocked.Contains("a_reefclaw") ? "礁钳占优" : "移动受阻") :
                unlocked.Contains("m_tidefin") ? "深水 · 潮鳍适应" :
                "深水 · 水压 " + Mathf.CeilToInt(Mathf.Max(0, 4f - deepExposure)) + " 秒";
            string condition = playerVenomTime > 0 ? "尾毒 " + Mathf.CeilToInt(playerVenomTime) + " 秒" :
                playerChillTime > 0 ? "寒意 " + Mathf.CeilToInt(playerChillTime) + " 秒" : "";
            Text(new Rect(991, 211, 245, 22), condition.Length > 0 ? condition :
                BiomeAt(playerPosition) == 3 ? waterStatus :
                "击杀 " + kills + "   ·   探索 " + visited.Count + "/4", tiny);
            if (boss != null)
            {
                Panel(new Rect(443, 18, 394, 68));
                string bossStatus = (boss.PoisonStacks > 0 ? "  毒" + boss.PoisonStacks : "") +
                    (boss.BleedStacks > 0 ? "  血" + boss.BleedStacks : "");
                Text(new Rect(465, 33, 355, 22), "潮汐巨兽   /   退潮之战" + bossStatus, small);
                Bar(new Rect(465, 62, 350, 12), boss.Hp / boss.MaxHp, new Color(.92f, .48f, .32f));
            }
            else if (coastEncounterStatus == 1 && coastEncounterTarget != null)
            {
                Panel(new Rect(443, 18, 394, 68));
                string target = coastEncounterKind == 1 ? "潮鳍试炼 · 追上标记鱼" :
                    "礁钳试炼 · 牵回 " + reefPulls + "/2";
                Text(new Rect(465, 31, 355, 24), target + "  " + DirectionTo(coastEncounterTarget.Position), small);
                Bar(new Rect(465, 62, 350, 9),
                    (coastEncounterDeadline - elapsed) / 40f, new Color(.56f, .84f, .91f));
            }
            else if (ecologyEventTime > 0)
            {
                Panel(new Rect(443, 18, 394, 68));
                Text(new Rect(465, 33, 355, 24), "生态异动  /  " + ecologyEventName, small);
                Bar(new Rect(465, 62, 350, 9), ecologyEventTime / 12f, new Color(.52f, .83f, .74f));
            }
            Panel(new Rect(22, 585, 475, 61));
            Text(new Rect(43, 599, 429, 35), ObjectiveText(), small);
            Panel(new Rect(22, 652, 1236, 55));
            Keycap(43, 666, "W", "移动", 112);
            Keycap(168, 666, "J", "攻击", 112);
            Keycap(293, 666, "⇧", "冲刺", 112);
            Keycap(418, 666, "Q", "流派技", 118);
            Keycap(543, 666, "E", "切换", 118);
            Keycap(668, 666, "TAB", "谱系", 118);
            string skillName = BuildSkillName();
            string skillStatus = skillName == "待形成构筑" ? "选择流派后解锁 Q 技能" :
                skillName + (buildSkillClock > 0 ?
                    "  冷却 " + Mathf.CeilToInt(buildSkillClock) + " 秒" : "  可用");
            Text(new Rect(790, 668, 296, 26), skillStatus, tiny);
            if (ActionButton(new Rect(1095, 661, 143, 37), "进化谱系", new Color(.22f, .48f, .41f))) screen = Screen.Evolution;
            if (notificationClock > 0)
            {
                Panel(new Rect(510, 585, 431, 61));
                Text(new Rect(530, 599, 393, 35), notification, small);
            }
            var feeding = pickups.FirstOrDefault(food => Vector2.Distance(food.Position, playerPosition) < .78f);
            if (feeding != null)
                Text(new Rect(548, 550, 310, 24), "进食中  ·  " + (feeding.Fruit ? "果实" :
                    CrabData.CreatureNames[Mathf.Clamp(feeding.OriginKind, 0, 11)] + "的猎物"), small);
        }

        private string ObjectiveText()
        {
            if (!coastChoiceTaken && elapsed < 22f)
                return "观察潮线生态 · " + Mathf.CeilToInt(22f - elapsed) + " 秒后选择适应路线";
            if (!coastChoiceTaken) return "选择潮鳍潜入深水，或用礁钳占据浅滩";
            if (coastEncounterStatus == 1)
                return coastEncounterKind == 1 ? "潮鳍：追入深水，捕获蓝色标记鱼" :
                    "礁钳：站在浅水中，对橙色标记鱼钳击两次";
            if (coastEncounterStatus == 4) return "返回海岸，开始潮线试炼";
            if (coastDecision == 2 && !returnSchoolSeen && elapsed >= 110f)
                return "放生的鱼群或已回潮：到海岸看看";
            if (!hasHit) return "当前目标：靠近并命中生物";
            if (!hasResource) return "当前目标：靠近食物自动进食";
            if (!hasEvolved) return "当前目标：升级后选择进化";
            if (boss != null) return "当前目标：击败它或坚持至退潮";
            return "当前目标：捕猎或采食，准备迎潮";
        }

        private string DirectionTo(Vector2 target)
        {
            Vector2 delta = target - playerPosition;
            if (delta.magnitude < 1.6f) return "就在附近";
            string vertical = delta.y > 1.5f ? "北" : delta.y < -1.5f ? "南" : "";
            string horizontal = delta.x > 1.5f ? "东" : delta.x < -1.5f ? "西" : "";
            return vertical + horizontal + " " + Mathf.CeilToInt(delta.magnitude) + "米";
        }

        private void DrawEnemyBars()
        {
            float scale = Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
            float offsetX = (UnityEngine.Screen.width - 1280 * scale) * .5f;
            float offsetY = (UnityEngine.Screen.height - 720 * scale) * .5f;
            var visible = new List<Enemy>();
            var positions = new List<Vector2>();
            foreach (var enemy in enemies)
            {
                if (enemy.Boss || Vector2.Distance(playerPosition, enemy.Position) >
                    (enemy == coastEncounterTarget ? 11f : 6f)) continue;
                var projected = worldCamera.WorldToScreenPoint(enemy.Position +
                    Vector2.up * Mathf.Max(.65f, enemy.VisualScale * .47f + .12f));
                if (projected.z <= 0) continue;
                float x = (projected.x - offsetX) / scale;
                float y = (UnityEngine.Screen.height - projected.y - offsetY) / scale;
                if (x < 45 || x > 1235 || y < 170 || y > 645) continue;
                visible.Add(enemy);
                positions.Add(new Vector2(x, y));
                float fraction = Mathf.Clamp01(enemy.Hp / enemy.MaxHp);
                Bar(new Rect(x - 24, y, 48, 5), fraction,
                    fraction <= .3f ? new Color(.96f, .80f, .40f) : enemy.Kind % 3 == 0 ? new Color(.55f, .89f, .60f) :
                    enemy.Kind % 3 == 1 ? new Color(.91f, .78f, .43f) : new Color(.91f, .54f, .45f));
                string status = (enemy.PoisonStacks > 0 ? "毒" + enemy.PoisonStacks : "") +
                    (enemy.PoisonStacks > 0 && enemy.BleedStacks > 0 ? "  ·  " : "") +
                    (enemy.BleedStacks > 0 ? "血" + enemy.BleedStacks : "");
                if (status.Length > 0)
                    Text(new Rect(x - 52, y + 6, 104, 20), status, tiny);
            }
            var placed = new List<Rect>();
            foreach (int index in Enumerable.Range(0, visible.Count)
                .OrderBy(i => visible[i] == coastEncounterTarget ? 0 : 1)
                .ThenBy(i => Vector2.Distance(playerPosition, visible[i].Position)).Take(5))
            {
                Vector2 point = positions[index];
                var plate = new Rect(point.x - 72, point.y - 34, 144, 25);
                if (placed.Any(other => other.Overlaps(plate)) ||
                    plate.Overlaps(new Rect(22, 18, 350, 190)) ||
                    plate.Overlaps(new Rect(969, 18, 289, 234))) continue;
                Fill(plate, new Color(.04f, .10f, .11f, .88f));
                Border(plate, visible[index] == coastEncounterTarget ? new Color(.87f, .76f, .43f) :
                    new Color(.30f, .50f, .43f, .82f), 1);
                Text(plate, (visible[index] == coastEncounterTarget ? "标记鱼 · " :
                    CrabData.CreatureNames[visible[index].Kind] + " · ") +
                    (visible[index].SpecialWindup > 0 ? "蓄力!" :
                    CrabData.CreatureRoles[visible[index].Kind % 3]), enemyName);
                placed.Add(plate);
            }
        }

        private void DrawChoice()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.012f, .030f, .034f, .95f));
            Panel(new Rect(53, 38, 1174, 643));
            Text(new Rect(87, 57, 560, 48), "进化抉择", heading);
            Text(new Rect(87, 109, 850, 30), !coastChoiceTaken ?
                "潮鳍与礁钳互斥：选择你要掌控的水域。" :
                "这一口食物留下了新的可能。请选择一种适应方式。", small);
            Fill(new Rect(87, 145, 1102, 1), new Color(.44f, .60f, .50f, .75f));
            Text(new Rect(945, 67, 236, 28), "第 " + level + " 级   ·   " +
                (offers.Count == 2 ? "二选一" : "三选一"), small);
            string[] branchNames = { "甲壳", "软体", "脊椎", "共生" };
            string[] branchIds = { "arthropod", "mollusk", "vertebrate", "special" };
            Color[] colors = { new Color(.90f,.46f,.35f), new Color(.67f,.52f,.86f),
                new Color(.47f,.77f,.53f), new Color(.49f,.79f,.87f) };
            for (int i = 0; i < offers.Count; i++)
            {
                var node = offers[i];
                int branchIndex = Array.IndexOf(branchIds, node.Branch);
                Color accent = colors[Mathf.Max(0, branchIndex)];
                float x = (offers.Count == 2 ? 280 : 87) + i * 370;
                Fill(new Rect(x + 5, 163, 347, 423), new Color(0, 0, 0, .42f));
                Fill(new Rect(x, 158, 347, 423), new Color(.075f, .15f, .16f, .98f));
                Border(new Rect(x, 158, 347, 423), Color.Lerp(accent, new Color(.25f,.40f,.36f), .44f), 2);
                Fill(new Rect(x, 158, 347, 7), accent);
                string buildStyle = BuildStyle(node.Id);
                Text(new Rect(x + 23, 178, 300, 28), branchNames[Mathf.Max(0, branchIndex)] +
                    (buildStyle.Length > 0 ? "   /   " + buildStyle + "构筑" :
                    node.Hidden ? "   /   隐藏进化" : "   /   适应分支"), small);
                Fill(new Rect(x + 74, 215, 200, 125), new Color(.11f, .22f, .22f, .75f));
                string artId = buildStyle == "毒蚀" ? "form_poison" :
                    buildStyle == "反伤" ? "form_reflect" :
                    buildStyle == "流血" ? "form_bleed" :
                    buildStyle == "墨雾" ? "form_control" :
                    buildStyle == "吞噬" ? "form_feast" :
                    node.Id == "m_tidefin" ? "form_tidefin" :
                    node.Id == "a_reefclaw" ? "form_reefclaw" :
                    branchIndex == 0 ? "crab" : branchIndex == 1 ? "ink" :
                    branchIndex == 2 ? "player" : "fruit";
                SpriteArt(new Rect(x + 119, 220, 110, 110), artId, Color.white);
                Text(new Rect(x + 23, 346, 300, 43), node.Name, heading);
                Text(new Rect(x + 23, 393, 300, 65), node.Description, small);
                Fill(new Rect(x + 23, 461, 301, 1), new Color(.45f, .59f, .49f, .65f));
                Text(new Rect(x + 23, 472, 301, 42), "生命 " + SignedStat(node.Hp) + "   攻击 " + SignedStat(node.Attack) +
                    "   护甲 " + SignedStat(node.Defense) + "\n蟹化 " + SignedStat(node.Crab) +
                    "   速度 " + SignedStat(node.Speed), tiny);
                if (ActionButton(new Rect(x + 23, 527, 301, 42), "选择 " + node.Name, Color.Lerp(accent, new Color(.20f,.36f,.32f), .48f)))
                    ChooseEvolution(node);
            }
            int poolSize = CrabData.Nodes.Count(CanUnlock);
            Text(new Rect(87, 614, 400, 30), "变异物质 " + Mathf.FloorToInt(evoPoints) + "   ·   选择 " + pendingChoices + " 次", small);
            Text(new Rect(480, 598, 380, 21), "食性亲和  林" + foodAffinity[0] + " 沙" + foodAffinity[1] +
                " 冰" + foodAffinity[2] + " 海" + foodAffinity[3] + " 果" + foodAffinity[4], tiny);
            Text(new Rect(480, 621, 380, 21), "林→脊椎  沙→甲壳  海→软体  冰/果→共生", tiny);
            bool coastLock = !coastChoiceTaken && offers.Any(node => node.Id == "m_tidefin") &&
                offers.Any(node => node.Id == "a_reefclaw");
            if (ActionButton(new Rect(868, 603, 321, 43), coastLock ? "先决定潮线适应" :
                poolSize > 3 && evoPoints >= 3 ? "重掷候选   /   3 点" : "暂不可重掷", new Color(.29f, .39f, .40f)) &&
                !coastLock && poolSize > 3 && evoPoints >= 3)
                RerollChoice();
        }

        private void DrawEcologyChoice()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.012f, .030f, .034f, .95f));
            Panel(new Rect(95, 54, 1090, 615));
            Text(new Rect(139, 83, 620, 49), "搁浅的鱼群", heading);
            Text(new Rect(139, 139, 978, 66),
                "退潮把一群海草鱼留在潮沟里。水线还在后退，电鳐已闻到它们的气味。\n你只能先处理眼前这一群。", small);
            Fill(new Rect(139, 208, 1002, 1), new Color(.43f, .61f, .52f, .75f));
            Fill(new Rect(230, 231, 386, 359), new Color(.18f, .16f, .12f, .96f));
            Border(new Rect(230, 231, 386, 359), new Color(.82f, .51f, .29f), 2);
            Fill(new Rect(230, 231, 386, 7), new Color(.82f, .51f, .29f));
            SpriteArt(new Rect(352, 246, 142, 116), "enemy9", Color.white);
            Text(new Rect(258, 365, 334, 43), "趁浅滩吞食", heading);
            Text(new Rect(258, 418, 334, 82),
                "立刻获得经验与变异物质。\n气味骤增，电鳐会循迹逼近。", small);
            if (ActionButton(new Rect(258, 527, 330, 44), "吞食鱼群", new Color(.56f, .31f, .23f)))
                ResolveCoastDecision(true);
            Fill(new Rect(664, 231, 386, 359), new Color(.10f, .20f, .23f, .96f));
            Border(new Rect(664, 231, 386, 359), new Color(.48f, .82f, .91f), 2);
            Fill(new Rect(664, 231, 386, 7), new Color(.48f, .82f, .91f));
            SpriteArt(new Rect(786, 246, 142, 116), "enemy9", new Color(.68f, .94f, 1f));
            Text(new Rect(692, 365, 334, 43), "推回水里", heading);
            Text(new Rect(692, 418, 334, 82),
                "缓一口气，冲淡身上的气味。\n稍后回到海岸，也许会再遇见它们。", small);
            if (ActionButton(new Rect(692, 527, 330, 44), "放生鱼群", new Color(.23f, .48f, .56f)))
                ResolveCoastDecision(false);
            Text(new Rect(139, 615, 900, 27), "潮水不会替你做这个决定。", muted);
        }

        private void DrawEvolution()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.015f, .02f, .03f, .86f));
            Panel(new Rect(44, 35, 1192, 648));
            Text(new Rect(73, 53, 560, 50), "进化谱系", heading);
            Text(new Rect(690, 61, 430, 32), "变异物质 " + Mathf.FloorToInt(evoPoints) + "  ·  用于重掷候选", label);
            if (ActionButton(new Rect(1132, 58, 78, 38), "返回", new Color(.28f, .35f, .39f))) screen = Screen.Playing;
            Text(new Rect(74, 105, 1100, 25), "升级时从三项候选中选一；这里可查看谱系和前置，隐藏进化需满足局内条件。", small);
            string[] branches = { "arthropod", "mollusk", "vertebrate", "special" };
            string[] titles = { "甲壳 · 蟹化", "软体 · 隐匿", "脊椎 · 猎杀", "共生 · 纯净" };
            Color[] colors = { new Color(.90f,.46f,.35f), new Color(.67f,.52f,.86f),
                new Color(.47f,.77f,.53f), new Color(.49f,.79f,.87f) };
            int rows = branches.Max(branch => CrabData.Nodes.Count(node => node.Branch == branch));
            float contentHeight = Mathf.Max(500, 55 + rows * 84);
            BeginCanvasScrollView(new Rect(73, 145, 1135, 501), contentHeight);
            for (int c = 0; c < 4; c++)
            {
                float x = c * 278;
                Fill(new Rect(x, 0, 266, 46), new Color(colors[c].r * .34f, colors[c].g * .34f, colors[c].b * .34f, .95f));
                Fill(new Rect(x, 0, 266, 4), colors[c]);
                Text(new Rect(x + 12, 10, 245, 30), titles[c], label);
                var nodes = CrabData.Nodes.Where(node => node.Branch == branches[c]).ToArray();
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = nodes[i];
                    float y = 55 + i * 84;
                    bool owned = unlocked.Contains(node.Id), available = CanUnlock(node);
                    Fill(new Rect(x, y, 266, 78), owned ? new Color(.12f,.27f,.25f,.94f) :
                        available ? new Color(.16f,.22f,.25f,.96f) : new Color(.09f,.12f,.15f,.92f));
                    Border(new Rect(x, y, 266, 78), new Color(colors[c].r, colors[c].g, colors[c].b, .42f), 1);
                    Text(new Rect(x + 10, y + 8, 180, 28), node.Name + (node.Hidden ? " ◇" : ""), small);
                    Text(new Rect(x + 10, y + 35, 244, 38), node.Description, tiny);
                    if (owned) Text(new Rect(x + 195, y + 9, 68, 24), "已获得", tiny);
                    else if (available) Text(new Rect(x + 194, y + 9, 68, 24), "可入池", tiny);
                    else
                    {
                        string state = node.Id == "m_tidefin" && unlocked.Contains("a_reefclaw") ||
                            node.Id == "a_reefclaw" && unlocked.Contains("m_tidefin") ? "互斥" :
                            node.Hidden && !HiddenReady(node) ? "隐藏" :
                            !node.Requires.All(unlocked.Contains) ? "前置" :
                            node.Id == "s_chaos" && crab != 0 ? "限零蟹" : "待解锁";
                        Text(new Rect(x + 194, y + 9, 68, 24), state, tiny);
                    }
                }
            }
            EndCanvasScrollView();
        }

        private void DrawPause()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.01f, .025f, .03f, .80f));
            Panel(new Rect(350, 148, 580, 424));
            Text(new Rect(393, 187, 490, 50), "潮汐暂歇", heading);
            Text(new Rect(393, 246, 500, 36), "第 " + level + " 级   ·   生存 " + Mathf.FloorToInt(elapsed / 60) + " 分 " + Mathf.FloorToInt(elapsed % 60) + " 秒", small);
            Fill(new Rect(393, 294, 493, 1), new Color(.47f, .59f, .48f, .7f));
            Text(new Rect(393, 317, 480, 71), "按 Tab 可查看谱系。潮汐来临后，击败掠食者，或坚持到退潮。", label);
            if (ActionButton(new Rect(393, 451, 232, 55), "继续演化", new Color(.22f, .49f, .38f))) screen = Screen.Playing;
            if (ActionButton(new Rect(650, 451, 232, 55), "结束本局", new Color(.43f, .28f, .28f))) EndRun(false);
        }

        private void DrawResult()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.012f, .03f, .034f, .92f));
            Panel(new Rect(167, 105, 946, 509));
            Text(new Rect(212, 139, 820, 33), "本次演化记录", small);
            Text(new Rect(212, 189, 802, 55), resultTitle, heading);
            Fill(new Rect(212, 255, 846, 1), new Color(.49f, .61f, .49f, .7f));
            Text(new Rect(212, 282, 615, 204), resultBody, small);
            Fill(new Rect(861, 282, 199, 190), new Color(.10f, .20f, .20f, .85f));
            Border(new Rect(861, 282, 199, 190), new Color(.43f, .56f, .47f, .7f), 1);
            SpriteArt(new Rect(888, 300, 145, 126), crab >= 10 ? "crab" : "player", Color.white);
            if (ActionButton(new Rect(212, 500, 253, 53), "再次演化", new Color(.22f, .49f, .38f))) StartRun();
            if (ActionButton(new Rect(483, 500, 253, 53), "查看基因库", new Color(.31f, .38f, .42f))) screen = Screen.GeneBank;
            if (ActionButton(new Rect(754, 500, 253, 53), "返回标题", new Color(.29f, .37f, .38f))) screen = Screen.Title;
        }

        private void DrawGeneBank()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(.012f, .03f, .034f, .92f));
            Panel(new Rect(175, 90, 930, 540));
            Text(new Rect(220, 132, 680, 49), "基因库", heading);
            Text(new Rect(220, 190, 760, 34), "剩余基因点  " + bankPoints + "    /    每一次演化都留下痕迹", label);
            Fill(new Rect(220, 246, 398, 225), new Color(.09f, .20f, .19f, .93f));
            Border(new Rect(220, 246, 398, 225), new Color(.42f, .67f, .57f), 2);
            SpriteArt(new Rect(247, 266, 95, 95), "fruit", Color.white);
            Text(new Rect(358, 274, 232, 40), "生命基因", heading);
            Text(new Rect(358, 326, 230, 31), "等级 " + bankHp + " / 5", small);
            Text(new Rect(247, 376, 340, 34), "每级：初始生命 +10", label);
            if (ActionButton(new Rect(247, 420, 340, 41), bankHp >= 5 ? "已满级" : "升级  /  " + (6 + bankHp * 5) + " 点", new Color(.23f, .49f, .39f))) BuyBank(true);
            Fill(new Rect(648, 246, 398, 225), new Color(.09f, .17f, .21f, .93f));
            Border(new Rect(648, 246, 398, 225), new Color(.54f, .58f, .74f), 2);
            SpriteArt(new Rect(675, 266, 95, 95), "form_bleed", Color.white);
            Text(new Rect(786, 274, 232, 40), "猎食基因", heading);
            Text(new Rect(786, 326, 230, 31), "等级 " + bankAttack + " / 5", small);
            Text(new Rect(675, 376, 340, 34), "每级：初始攻击 +2", label);
            if (ActionButton(new Rect(675, 420, 340, 41), bankAttack >= 5 ? "已满级" : "升级  /  " + (6 + bankAttack * 5) + " 点", new Color(.35f, .38f, .52f))) BuyBank(false);
            if (ActionButton(new Rect(220, 518, 242, 52), "返回标题", new Color(.29f, .38f, .39f))) screen = Screen.Title;
        }
    }
}
