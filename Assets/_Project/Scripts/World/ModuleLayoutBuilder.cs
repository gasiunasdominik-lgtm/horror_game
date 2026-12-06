using Unity.AI.Navigation;
using UnityEngine;
using Vchod.Core;
using Vchod.Player;
using Vchod.Systems;

namespace Vchod.World
{
    /// <summary>
    /// Turns a LayoutPlan into greybox geometry from module prefabs, and rebuilds the
    /// floor in the dark: every time the staircase light goes off, the next layout of
    /// the same seed replaces the current one (GDD: the house reshuffles at light-off).
    /// </summary>
    public sealed class ModuleLayoutBuilder : MonoBehaviour
    {
        public const string LayoutStream = "layout";

        [SerializeField] private HouseConfig config;
        [SerializeField] private LightTimer lightTimer;
        [SerializeField] private PlayerController player;
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private bool reshuffleOnLightOff = true;

        private int _neighbourFloor = -1;
        private int _neighbourCell = -1;
        private bool _neighbourTrap;
        private bool _neighbourDone;
        private int _radioFloor = -1, _radioCell = -1, _argumentFloor = -1, _argumentCell = -1;
        // Story pieces this round: index = floor. Taken ones do not come back after a reshuffle.
        private System.Collections.Generic.List<int> _storyIds = new();
        private readonly System.Collections.Generic.HashSet<int> _storyTaken = new();

        public void MarkStoryTaken(int id) => _storyTaken.Add(id);

        private Transform _floorRoot;
        private bool _reshufflePending;
        // After a floor swap the player stands on the other floor's half-landing: no swap back
        // until they have stepped off it.
        private bool _landingArmed = true;
        private const float LandingDepth = 1.0f;
        private const float LandingTrigger = 1.0f;

        public HouseConfig Config => config;
        public LayoutPlan Plan { get; private set; }
        public int ReshuffleIndex { get; private set; }
        public uint LayoutHash { get; private set; }
        public Vector3 CoSourcePosition { get; private set; }
        public bool HasCoSource { get; private set; }
        public int Floor { get; private set; }
        public bool IsPlayerFloor => Floor == config.playerFloor;
        public bool IsTopFloor => Floor == config.floorCount - 1;
        public int FloorCount => config.floorCount;
        /// <summary>Where the player stands after coming out of this floor's fire door, and their yaw.</summary>
        public Vector3 FireDoorPoint { get; private set; }
        /// <summary>Standing points in front of the flats' doors on this floor (the firefighter knocks there).</summary>
        public readonly System.Collections.Generic.List<Vector3> DoorFronts = new();
        /// <summary>The door itself, same order as DoorFronts.</summary>
        public readonly System.Collections.Generic.List<Vector3> DoorWalls = new();
        public float FireDoorYaw { get; private set; }
        public int HomeFloor => config.playerFloor;
        /// <summary>
        /// Safe arrival point: on the ground floor beside the stairs (round start); upper floors have
        /// the down flight there, so the first corridor cell instead.
        /// </summary>
        public Vector3 StartPoint => Floor == 0
            ? GetCellCenter(LayoutPlan.StartIndex) + config.startOffset
            : GetCellCenter(Plan.MainPath[1]);

        private void OnEnable() => EventBus.Subscribe<LightTurnedOff>(OnLightOff);
        private void OnDisable() => EventBus.Unsubscribe<LightTurnedOff>(OnLightOff);

        private void Start()
        {
            Floor = 0;
            _neighbourFloor = NeighbourPlacement.FloorFor(SeedService.Seed, config.playerFloor, config.neighbourTrapChance);
            _radioFloor = NeighbourPlacement.FloorForOther(SeedService.Seed, NeighbourPlacement.RadioStream, config.floorCount);
            _argumentFloor = NeighbourPlacement.FloorForOther(SeedService.Seed, NeighbourPlacement.ArgumentStream, config.floorCount);
            _storyIds = StorySelection.Pick(SeedService.Seed, StoryProgress.Collected, config.floorCount);
            _storyTaken.Clear();
            Build(0);
            player.Teleport(StartPoint, Direction.North.Yaw());
        }

        private void OnLightOff(LightTurnedOff e)
        {
            if (!reshuffleOnLightOff) return;
            // Never rebuild around a hidden player: the wardrobe would vanish with them inside.
            if (player.IsHidden) _reshufflePending = true;
            else Reshuffle();
        }

        private void Update()
        {
            UpdateStairs();
            if (!_reshufflePending || player.IsHidden) return;
            _reshufflePending = false;
            if (lightTimer == null || !lightTimer.IsOn) Reshuffle();
        }

        /// <summary>
        /// The half-landing between floors exists on both: as the up landing (+half) of the lower
        /// floor and the down landing (−half) of the upper one. Stepping onto it swaps the floor
        /// and shifts the player by one storey, so nothing visibly jumps.
        /// </summary>
        private void UpdateStairs()
        {
            if (Plan == null || player.IsHidden) return;
            var p = player.transform.position;
            var onLanding = IsInStairwell(p) && WallDistanceSouth(p) < LandingDepth;
            if (!onLanding)
            {
                _landingArmed = true;
                return;
            }
            if (!_landingArmed) return;
            if (p.y > LandingTrigger && !IsTopFloor) GoToFloor(Floor + 1);
            else if (p.y < -LandingTrigger && Floor > 0) GoToFloor(Floor - 1);
        }

        private float WallDistanceSouth(Vector3 world) =>
            world.z - (GetCellCenter(LayoutPlan.StartIndex).z - config.cellSize * 0.5f + config.wallThickness);

        /// <summary>Swaps to another floor, keeping the player's spot on the stairs.</summary>
        public void GoToFloor(int floor) => GoToFloor(floor, viaStairs: true);

        public void GoToFloor(int floor, bool viaStairs)
        {
            floor = Mathf.Clamp(floor, 0, config.floorCount - 1);
            if (floor == Floor) return;
            var from = Floor;
            var shift = (from - floor) * config.floorHeight;
            Floor = floor;
            _landingArmed = false;
            EventBus.Publish(new FloorChanged { From = from, To = floor, ViaStairs = viaStairs });
            Build(ReshuffleIndex);
            player.ShiftBy(Vector3.up * shift); // keeps the walk going: no stop, no turn
        }

        /// <summary>Next layout of the same seed. The player keeps their depth along the corridor.</summary>
        public void Reshuffle()
        {
            var anchor = CapturePlayerAnchor();
            Build(ReshuffleIndex + 1);
            RestorePlayerAnchor(anchor);
        }

        public void Build(int reshuffleIndex)
        {
            ReshuffleIndex = reshuffleIndex;
            var layoutSeed = SeedService.DeriveSeed(SeedService.Seed, $"{LayoutStream}/f{Floor}", reshuffleIndex);
            Plan = LayoutGenerator.Generate(layoutSeed, config.rules, IsPlayerFloor);
            _ghostAbove = IsTopFloor ? null : PlanFor(Floor + 1, reshuffleIndex);
            _ghostBelow = Floor > 0 ? PlanFor(Floor - 1, reshuffleIndex) : null;
            _neighbourCell = Floor == _neighbourFloor ? NeighbourPlacement.DoorCell(Plan, SeedService.Seed, Floor, reshuffleIndex) : -1;
            _neighbourTrap = Floor == config.playerFloor;
            _radioCell = Floor == _radioFloor
                ? NeighbourPlacement.OtherDoorCell(Plan, SeedService.Seed, NeighbourPlacement.RadioStream, Floor, reshuffleIndex, _neighbourCell) : -1;
            _argumentCell = Floor == _argumentFloor
                ? NeighbourPlacement.OtherDoorCell(Plan, SeedService.Seed, NeighbourPlacement.ArgumentStream, Floor, reshuffleIndex, _neighbourCell, _radioCell) : -1;
            HasCoSource = false;
            DoorFronts.Clear();
            DoorWalls.Clear();
            CoSourcePosition = new Vector3(0f, -1000f, 0f); // other floors: far away, detector silent
            LayoutHash = Plan.ComputeHash();

            if (_floorRoot != null)
            {
                // Detach and deactivate first: old colliders vanish this frame and the NavMesh
                // bake below only sees the new floor. Destroy happens at frame end.
                _floorRoot.SetParent(null);
                _floorRoot.gameObject.SetActive(false);
                Destroy(_floorRoot.gameObject);
            }
            if (_ghostRoot != null)
            {
                _ghostRoot.SetParent(null);
                _ghostRoot.gameObject.SetActive(false);
                Destroy(_ghostRoot.gameObject);
                _ghostRoot = null;
            }
            _floorRoot = new GameObject($"Floor{Floor}_{reshuffleIndex}").transform;
            _floorRoot.SetParent(transform, false);

            for (var i = 0; i < Plan.Count; i++) BuildCell(i, Plan.Cells[i]);
            PlaceStoryPiece(reshuffleIndex);

            var lightOn = lightTimer != null && lightTimer.IsOn;
            foreach (var lamp in _floorRoot.GetComponentsInChildren<StairLamp>()) lamp.SetOn(lightOn);
            foreach (var button in _floorRoot.GetComponentsInChildren<LightButton>()) button.Bind(lightTimer);
            if (navMeshSurface != null) navMeshSurface.BuildNavMesh();
            BuildGhosts(); // after the bake: the NavMesh is this floor only

            EventBus.Publish(new LayoutRebuilt
            {
                Seed = SeedService.Seed,
                ReshuffleIndex = reshuffleIndex,
                LayoutHash = LayoutHash,
                Floor = Floor,
            });
        }

        private void BuildCell(int index, LayoutCell cell)
        {
            var root = new GameObject($"Cell{index}_{cell.Feature}").transform;
            root.SetParent(_floorRoot, false);
            var center = GetCellCenter(index);
            var up = Vector3.up * config.wallHeight;

            if (index == LayoutPlan.StartIndex)
            {
                BuildStairwell(center, root, Floor, _ghostAbove != null, _ghostBelow != null);
            }
            else
            {
                Spawn(config.floorPrefab, center, Quaternion.identity, root);
                Spawn(config.ceilingPrefab, center + up, Quaternion.identity, root);
                Spawn(config.lampPrefab, center + up, Quaternion.identity, root);
            }

            foreach (var d in DirectionUtil.All)
                if (!cell.IsOpen(d)) Spawn(config.wallPrefab, WallPoint(center, d), Inward(d), root);

            var feature = cell.Feature switch
            {
                CellFeature.ApartmentDoor => config.apartmentDoorPrefab,
                CellFeature.PlayerDoor => config.playerDoorPrefab,
                CellFeature.Window => config.windowPrefab,
                CellFeature.Elevator => config.elevatorPrefab,
                _ => null,
            };
            if (cell.Feature == CellFeature.ApartmentDoor)
            {
                DoorWalls.Add(WallPoint(center, cell.FeatureSide));
                DoorFronts.Add(WallPoint(center, cell.FeatureSide) + Inward(cell.FeatureSide) * Vector3.forward * 0.75f);
            }
            if (index == _neighbourCell && config.neighbourDoorPrefab != null)
            {
                var go = Instantiate(config.neighbourDoorPrefab, WallPoint(center, cell.FeatureSide), Inward(cell.FeatureSide), root);
                go.GetComponent<Neighbour>().Setup(this, player, _neighbourTrap, _neighbourDone);
            }
            else if (index == _radioCell && config.radioDoorPrefab != null)
            {
                var go = Instantiate(config.radioDoorPrefab, WallPoint(center, cell.FeatureSide), Inward(cell.FeatureSide), root);
                go.GetComponent<RadioNeighbour>().Setup(player);
            }
            else if (index == _argumentCell && config.arguingDoorPrefab != null)
            {
                Instantiate(config.arguingDoorPrefab, WallPoint(center, cell.FeatureSide), Inward(cell.FeatureSide), root);
            }
            else if (feature != null)
            {
                Spawn(feature, WallPoint(center, cell.FeatureSide), Inward(cell.FeatureSide), root);
            }

            var hiding = cell.Hiding switch
            {
                HidingKind.Wardrobe => config.wardrobePrefab,
                HidingKind.Table => config.tablePrefab,
                _ => null,
            };
            if (hiding != null) Spawn(hiding, WallPoint(center, cell.HidingSide), Inward(cell.HidingSide), root);

            if (cell.HasFireDoor && config.fireDoorPrefab != null)
            {
                var wall = WallPoint(center, cell.FireDoorSide);
                var go = Instantiate(config.fireDoorPrefab, wall, Inward(cell.FireDoorSide), root);
                go.GetComponent<FireDoor>()?.Setup(this, player);
                FireDoorPoint = wall + Inward(cell.FireDoorSide) * Vector3.forward * 0.9f;
                FireDoorYaw = cell.FireDoorSide.Yaw() + 180f;
            }

            if (cell.HasSwitch)
            {
                // Off-centre, so it never sits behind a door, window or wardrobe on the next wall.
                var rot = Inward(cell.SwitchSide);
                Spawn(config.lightButtonPrefab, WallPoint(center, cell.SwitchSide) + rot * Vector3.right * config.switchOffset, rot, root);
            }

            if (index == LayoutPlan.StartIndex)
            {
                // The switch is on the stairwell's east wall by the corridor opening, clear of the down flight.
                var pos = WallPoint(center, Direction.East) + ToVector(Direction.North) * 1.65f;
                Spawn(config.lightButtonPrefab, pos, Inward(Direction.East), root);
            }

            if (cell.IsCoSource)
            {
                HasCoSource = true;
                CoSourcePosition = center + ToVector(cell.FeatureSide) * (config.cellSize * 0.5f + config.coSourceDepth)
                                   + Vector3.up * 1.2f;
            }
        }

        /// <summary>
        /// The neighbour's fire door: straight to the floor above, arriving in its first corridor
        /// cell. Not via the stairs, so the firefighter does not follow.
        /// </summary>
        public void TakeShortcut()
        {
            _neighbourDone = true;
            if (IsTopFloor) return;
            CutTo(() =>
            {
                GoToFloor(Floor + 1, viaStairs: false);
                var cell = Plan.Cells[Plan.MainPath[1]];
                player.Teleport(StartPoint, cell.InDirection.Yaw());
            });
        }

        // A cut instead of a jump: fade to black, a beat of climbing in the dark, fade back in.
        private const float CutOut = 0.45f, CutHold = 0.7f, CutIn = 0.6f;
        private bool _cutting;

        public bool IsCutting => _cutting;

        private void CutTo(System.Action move)
        {
            if (_cutting) return;
            StartCoroutine(Cut(move));
        }

        private System.Collections.IEnumerator Cut(System.Action move)
        {
            _cutting = true;
            player.SetInputLock(this, true);
            EventBus.Publish(new ScreenFadeRequested { Alpha = 1f, Duration = CutOut });
            yield return new WaitForSeconds(CutOut);
            move();
            yield return new WaitForSeconds(CutHold);
            EventBus.Publish(new ScreenFadeRequested { Alpha = 0f, Duration = CutIn });
            player.SetInputLock(this, false);
            _cutting = false;
        }

        /// <summary>This floor's story piece on a free wall of a seeded cell (never over a switch, hiding spot or door).</summary>
        private void PlaceStoryPiece(int reshuffleIndex)
        {
            if (config.storyPiecePrefab == null || Floor >= _storyIds.Count) return;
            var id = _storyIds[Floor];
            if (_storyTaken.Contains(id)) return;
            var options = new System.Collections.Generic.List<(int cell, Direction side)>();
            for (var i = 1; i < Plan.Count; i++)
            {
                var c = Plan.Cells[i];
                var sides = LayoutGenerator.FreeSides(c);
                if (c.Hiding != HidingKind.None) sides.Remove(c.HidingSide);
                if (c.HasSwitch) sides.Remove(c.SwitchSide);
                foreach (var d in sides) options.Add((i, d));
            }
            if (options.Count == 0) return;
            var rng = new System.Random(SeedService.DeriveSeed(SeedService.Seed, $"story/f{Floor}", reshuffleIndex));
            var (cellIndex, side) = options[rng.Next(options.Count)];
            var go = Instantiate(config.storyPiecePrefab, WallPoint(GetCellCenter(cellIndex), side), Inward(side), _floorRoot);
            go.GetComponent<StoryPickup>().Setup(id, this);
        }

        /// <summary>
        /// FEEL #2 escape route: the fire door's emergency stairs, one floor up or down, coming out
        /// of the other floor's fire door. Not the main stairs, so a hunting firefighter loses you.
        /// </summary>
        public void TakeFireStairs(bool up)
        {
            var target = Floor + (up ? 1 : -1);
            if (target < 0 || target >= config.floorCount) return;
            CutTo(() =>
            {
                GoToFloor(target, viaStairs: false);
                player.Teleport(FireDoorPoint, FireDoorYaw);
                EventBus.Publish(new NoiseMade { Position = FireDoorPoint, Radius = 5f }); // the heavy door slams
            });
        }

        /// <summary>
        /// Two-flight panelák stairwell. Pieces are authored in the stairwell frame: origin on the
        /// south wall's inner face, +Z north. The floors above and below are built too (ghosts),
        /// so the stairwell is one continuous shaft and the floor swap on the landing shows
        /// nothing new. Where no floor is built, the visual-only flights and repeated walls
        /// stand in for it, so looking up or down never shows the void.
        /// </summary>
        private void BuildStairwell(Vector3 center, Transform root, int floor, bool builtAbove, bool builtBelow)
        {
            var origin = WallPoint(center, Direction.South);
            var frame = Inward(Direction.South);
            var top = floor == config.floorCount - 1;
            Spawn(config.stairwellFloorPrefab, origin, frame, root);
            if (top) Spawn(config.stairwellCeilingPrefab, origin, frame, root); // otherwise open to the floor above
            Spawn(config.lampPrefab, center + ToVector(Direction.North) * 0.9f + Vector3.up * config.wallHeight, Quaternion.identity, root);
            if (top) Spawn(config.stairwellTopRailPrefab, origin, frame, root);
            else RemoveParts(SpawnGet(config.stairwellPrefab, origin, frame, root), builtAbove, "Above");
            if (floor == 0)
            {
                Spawn(config.stairwellGroundPrefab, origin, frame, root);
                Spawn(config.entrancePrefab, WallPoint(center, Direction.East) + ToVector(Direction.North) * 0.95f, Inward(Direction.East), root);
            }
            else RemoveParts(SpawnGet(config.stairsDownPrefab, origin, frame, root), builtBelow, "Below");

            PaintFloorNumber(center, root, floor);

            var storey = Vector3.up * config.floorHeight;
            foreach (var d in DirectionUtil.All)
            {
                if (!builtAbove) Spawn(config.wallPrefab, WallPoint(center, d) + storey, Inward(d), root);
                if (!builtBelow) Spawn(config.wallPrefab, WallPoint(center, d) - storey, Inward(d), root);
            }
        }

        // Painted floor number on the stairwell wall (FEEL #4: where am I).
        // Seven-segment strokes from boxes: lit like the wall, so it is unreadable in the dark.
        private Material _paint;

        private void PaintFloorNumber(Vector3 center, Transform root, int floor)
        {
            var segments = FloorNumber.Segments(floor);
            if (segments == 0) return;
            if (_paint == null)
            {
                var wall = config.wallPrefab != null ? config.wallPrefab.GetComponentInChildren<MeshRenderer>() : null;
                if (wall == null) return;
                _paint = new Material(wall.sharedMaterial) { name = "M_FloorPaint" };
                var red = new Color(0.42f, 0.07f, 0.05f);
                if (_paint.HasProperty("_BaseColor")) _paint.SetColor("_BaseColor", red);
                _paint.color = red;
            }
            // West wall above the foot of the up flight: faces whoever comes up the east flight
            // or in from the corridor (the east wall has the entrance door on the ground floor).
            var rot = Inward(Direction.West);
            var origin = WallPoint(center, Direction.West) + ToVector(Direction.North) * 1.25f + Vector3.up * 2.0f;
            var number = new GameObject("FloorNumber").transform;
            number.SetParent(root, false);
            number.SetPositionAndRotation(origin, rot);
            foreach (var (pos, size) in FloorNumber.Boxes(segments))
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(go.GetComponent<Collider>());
                go.name = "Stroke";
                go.transform.SetParent(number, false);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                go.GetComponent<MeshRenderer>().sharedMaterial = _paint;
            }
        }

        private static GameObject SpawnGet(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent) =>
            prefab != null ? Instantiate(prefab, position, rotation, parent) : null;

        /// <summary>Drops the visual-only stand-ins (named by prefix) when the real floor is built there.</summary>
        private static void RemoveParts(GameObject go, bool remove, string prefix)
        {
            if (go == null || !remove) return;
            for (var i = go.transform.childCount - 1; i >= 0; i--)
            {
                var child = go.transform.GetChild(i);
                if (child.name.StartsWith(prefix)) DestroyImmediate(child.gameObject);
            }
        }

        // Ghost floors: the floors above and below, as they will be built when the player gets
        // there (same seed and reshuffle), but only the look of the cells near the stairwell.
        // Seen up and down the stairs, so the floor swap on the landing changes nothing on screen.
        private const int GhostDepth = 2;
        private LayoutPlan _ghostAbove;
        private LayoutPlan _ghostBelow;
        private Transform _ghostRoot;

        private LayoutPlan PlanFor(int floor, int reshuffleIndex)
        {
            var seed = SeedService.DeriveSeed(SeedService.Seed, $"{LayoutStream}/f{floor}", reshuffleIndex);
            return LayoutGenerator.Generate(seed, config.rules, floor == config.playerFloor);
        }

        private void BuildGhosts()
        {
            if (_ghostAbove == null && _ghostBelow == null) return;
            // Built inactive: no Awake/OnEnable, so no hiding spot or noise source registers itself.
            _ghostRoot = new GameObject("Ghosts").transform;
            _ghostRoot.gameObject.SetActive(false);
            _ghostRoot.SetParent(transform, false);
            if (_ghostAbove != null) BuildGhost(_ghostAbove, Floor + 1, config.floorHeight);
            if (_ghostBelow != null) BuildGhost(_ghostBelow, Floor - 1, -config.floorHeight);
            StripToLook(_ghostRoot);
            _ghostRoot.gameObject.SetActive(true);
        }

        private void BuildGhost(LayoutPlan plan, int floor, float height)
        {
            var neighbour = floor == _neighbourFloor ? NeighbourPlacement.DoorCell(plan, SeedService.Seed, floor, ReshuffleIndex) : -1;
            var radio = floor == _radioFloor
                ? NeighbourPlacement.OtherDoorCell(plan, SeedService.Seed, NeighbourPlacement.RadioStream, floor, ReshuffleIndex, neighbour) : -1;
            var argument = floor == _argumentFloor
                ? NeighbourPlacement.OtherDoorCell(plan, SeedService.Seed, NeighbourPlacement.ArgumentStream, floor, ReshuffleIndex, neighbour, radio) : -1;
            var root = new GameObject($"Ghost{floor}").transform;
            root.SetParent(_ghostRoot, false);
            var up = Vector3.up * config.wallHeight;
            for (var i = 0; i < plan.Count; i++)
            {
                var cell = plan.Cells[i];
                if (cell.Depth > GhostDepth) continue;
                var center = transform.position + new Vector3(cell.Pos.X * config.cellSize, height, cell.Pos.Z * config.cellSize);
                if (i == LayoutPlan.StartIndex)
                {
                    // The ghost's own stairwell: the real floor is built on the near side.
                    BuildStairwell(center, root, floor, builtAbove: height < 0f, builtBelow: height > 0f);
                    foreach (var d in DirectionUtil.All)
                        if (!cell.IsOpen(d)) Spawn(config.wallPrefab, WallPoint(center, d), Inward(d), root);
                    continue;
                }
                Spawn(config.floorPrefab, center, Quaternion.identity, root);
                Spawn(config.ceilingPrefab, center + up, Quaternion.identity, root);
                Spawn(config.lampPrefab, center + up, Quaternion.identity, root);
                foreach (var d in DirectionUtil.All)
                    if (!cell.IsOpen(d)) Spawn(config.wallPrefab, WallPoint(center, d), Inward(d), root);
                var feature = i == neighbour ? config.neighbourDoorPrefab
                    : i == radio ? config.radioDoorPrefab
                    : i == argument ? config.arguingDoorPrefab
                    : cell.Feature switch
                    {
                        CellFeature.ApartmentDoor => config.apartmentDoorPrefab,
                        CellFeature.PlayerDoor => config.playerDoorPrefab,
                        CellFeature.Window => config.windowPrefab,
                        CellFeature.Elevator => config.elevatorPrefab,
                        _ => null,
                    };
                if (feature != null) Spawn(feature, WallPoint(center, cell.FeatureSide), Inward(cell.FeatureSide), root);
                var hiding = cell.Hiding switch
                {
                    HidingKind.Wardrobe => config.wardrobePrefab,
                    HidingKind.Table => config.tablePrefab,
                    _ => null,
                };
                if (hiding != null) Spawn(hiding, WallPoint(center, cell.HidingSide), Inward(cell.HidingSide), root);
                if (cell.HasFireDoor) Spawn(config.fireDoorPrefab, WallPoint(center, cell.FireDoorSide), Inward(cell.FireDoorSide), root);
                if (cell.HasSwitch)
                {
                    var rot = Inward(cell.SwitchSide);
                    Spawn(config.lightButtonPrefab, WallPoint(center, cell.SwitchSide) + rot * Vector3.right * config.switchOffset, rot, root);
                }
            }
        }

        /// <summary>Keeps meshes only: no scripts, colliders, sounds or lights (cheap, inert).</summary>
        private static void StripToLook(Transform root)
        {
            // Reverse order: a script that requires another (RequireComponent) comes after it.
            var scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (var i = scripts.Length - 1; i >= 0; i--) DestroyImmediate(scripts[i]);
            var rest = root.GetComponentsInChildren<Component>(true);
            for (var i = rest.Length - 1; i >= 0; i--)
            {
                var c = rest[i];
                if (c is Transform or MeshFilter or MeshRenderer) continue;
                DestroyImmediate(c);
            }
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (prefab != null) Instantiate(prefab, position, rotation, parent);
        }

        private Vector3 WallPoint(Vector3 center, Direction side) =>
            center + ToVector(side) * (config.cellSize * 0.5f - config.wallThickness);

        /// <summary>Wall-mounted prefabs face +Z into the cell.</summary>
        private static Quaternion Inward(Direction side) => Quaternion.Euler(0f, side.Yaw() + 180f, 0f);

        private static Vector3 ToVector(Direction d)
        {
            var o = d.Offset();
            return new Vector3(o.X, 0f, o.Z);
        }

        public Vector3 GetCellCenter(int index)
        {
            var p = Plan.Cells[index].Pos;
            return transform.position + new Vector3(p.X * config.cellSize, 0f, p.Z * config.cellSize);
        }

        public int CellIndexAt(Vector3 world)
        {
            if (Plan == null) return -1;
            var local = world - transform.position;
            return Plan.IndexOf(new GridPos(Mathf.RoundToInt(local.x / config.cellSize),
                Mathf.RoundToInt(local.z / config.cellSize)));
        }

        public bool IsInStairwell(Vector3 world) => CellIndexAt(world) == LayoutPlan.StartIndex;

        public float FloorHeight => config.floorHeight;

        /// <summary>A point in the stairwell frame (origin on the south wall's inner face, +Z north) in world space.</summary>
        public Vector3 StairwellToWorld(Vector3 local) =>
            WallPoint(GetCellCenter(LayoutPlan.StartIndex), Direction.South) + Inward(Direction.South) * local;

        private struct PlayerAnchor
        {
            public bool Valid;
            public int Depth;
            public Vector3 Local;
            public float RelativeYaw;
        }

        private PlayerAnchor CapturePlayerAnchor()
        {
            var index = CellIndexAt(player.transform.position);
            if (index < 0) return default;
            var cell = Plan.Cells[index];
            var frameYaw = cell.InDirection.Yaw();
            return new PlayerAnchor
            {
                Valid = true,
                Depth = cell.Depth,
                Local = Quaternion.Euler(0f, -frameYaw, 0f) * (player.transform.position - GetCellCenter(index)),
                RelativeYaw = player.transform.eulerAngles.y - frameYaw,
            };
        }

        /// <summary>
        /// Puts the player in the cell at the same corridor depth, same relative spot and heading.
        /// In the dark this reads as disorientation, never as being stuck in a wall.
        /// </summary>
        private void RestorePlayerAnchor(PlayerAnchor anchor)
        {
            if (!anchor.Valid || anchor.Depth == 0) return; // the stairwell never changes

            var target = Plan.MainPath[Mathf.Min(anchor.Depth, Plan.MainPath.Count - 1)];
            var frameYaw = Plan.Cells[target].InDirection.Yaw();
            var local = anchor.Local;
            local.x = Mathf.Clamp(local.x, -config.safeHalfExtent, config.safeHalfExtent);
            local.z = Mathf.Clamp(local.z, -config.safeHalfExtent, config.safeHalfExtent);
            var position = GetCellCenter(target) + Quaternion.Euler(0f, frameYaw, 0f) * local;
            player.Teleport(position, frameYaw + anchor.RelativeYaw);
        }
    }
}
