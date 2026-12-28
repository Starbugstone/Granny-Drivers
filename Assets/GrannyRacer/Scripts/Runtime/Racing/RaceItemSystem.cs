using GrannyRacer.Walker;
using UnityEngine;

namespace GrannyRacer.Racing
{
    [DefaultExecutionOrder(-700)]
    public sealed class RaceItemSystem : MonoBehaviour
    {
        [SerializeField] private RaceController race;
        [SerializeField, Min(1f)] private float pickupRespawnSeconds = 5f;
        [SerializeField, Min(1f)] private float trapLifetime = 14f;
        [SerializeField, Min(.1f)] private float trapSlowSeconds = 1.3f;
        private RaceItemInventory[] inventories;
        private bool[] pendingUse;
        private Transform[] pickups;
        private float[] pickupTimers;
        private Transform[] shields;
        private readonly Trap[] traps = new Trap[12];
        private Material pickupMaterial;
        private Material trapMaterial;
        private Material shieldMaterial;
        private Transform worldRoot;
        private uint randomState = 7243;
        private AudioSource feedback;
        private AudioClip pickupSound;
        private AudioClip useSound;
        private AudioClip hitSound;
        public int PickupsCollected { get; private set; }
        public int ItemsUsed { get; private set; }
        public int TrapHits { get; private set; }
        public string LastFeedback { get; private set; } = "F / LB: use held item";
        public float FeedbackRemaining { get; private set; }
        private struct Trap { public Transform visual; public float remaining; public float age; public int owner; }

        public RaceItemInventory Inventory(int racerIndex) => inventories[racerIndex];
        public void Configure(RaceController controller) => race = controller;

        private void Awake()
        {
            if (race == null) race = GetComponent<RaceController>();
            inventories = new RaceItemInventory[race.RacerCount];
            pendingUse = new bool[race.RacerCount];
            shields = new Transform[race.RacerCount];
            for (var i = 0; i < inventories.Length; i++) inventories[i] = new RaceItemInventory();
            feedback = gameObject.AddComponent<AudioSource>();
            feedback.playOnAwake = false; feedback.volume = .22f;
            pickupSound = CreateCue("Item collected", 740f);
            useSound = CreateCue("Item used", 980f);
            hitSound = CreateCue("Wool hit", 190f);
            race.RaceReset += ResetItems;
        }

        private void Start()
        {
            if (race.Route == null) { enabled = false; return; }
            worldRoot = new GameObject("Race item pool").transform;
            pickupMaterial = CreateMaterial("Item box gold", new Color(1f, .7f, .08f));
            trapMaterial = CreateMaterial("Wool trap coral", new Color(.95f, .24f, .35f));
            shieldMaterial = CreateMaterial("Umbrella teal", new Color(.08f, .8f, .75f));
            pickups = new Transform[9]; pickupTimers = new float[pickups.Length];
            for (var row = 0; row < 3; row++)
            {
                var centre = race.Route.Sample(race.Route.Length * (.13f + row * .29f), out var forward, out var width);
                var right = Vector3.Cross(Vector3.up, forward);
                for (var lane = 0; lane < 3; lane++)
                {
                    var i = row * 3 + lane;
                    pickups[i] = Primitive("Item box", PrimitiveType.Cube, pickupMaterial, worldRoot);
                    pickups[i].position = centre + right * ((lane - 1) * Mathf.Min(2f, width * .24f)) + Vector3.up * .85f;
                    pickups[i].localScale = Vector3.one * .85f;
                    var label = new GameObject("Item marker").AddComponent<TextMesh>();
                    label.transform.SetParent(pickups[i], false); label.transform.localPosition = new Vector3(0, .85f, 0);
                    label.text = "?"; label.fontSize = 70; label.characterSize = .07f;
                    label.anchor = TextAnchor.MiddleCenter; label.color = Color.white;
                }
            }
            for (var i = 0; i < traps.Length; i++)
            {
                traps[i].visual = Primitive("Wool trap", PrimitiveType.Sphere, trapMaterial, worldRoot);
                traps[i].visual.localScale = new Vector3(1.6f, .35f, 1.6f);
                traps[i].visual.gameObject.SetActive(false);
            }
            for (var i = 0; i < shields.Length; i++)
            {
                shields[i] = Primitive("Umbrella shield", PrimitiveType.Sphere, shieldMaterial, race.Racers[i].transform);
                shields[i].localPosition = new Vector3(0, 1.35f, 0);
                shields[i].localScale = new Vector3(1.8f, .25f, 1.8f);
                shields[i].gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (race.State != RaceState.Racing) return;
            for (var i = 0; i < race.RacerCount; i++)
                if (race.Racers[i].InputSource != null && race.Racers[i].InputSource.Sample().UseItem)
                    pendingUse[i] = true;
        }

        private void FixedUpdate()
        {
            if (race.State != RaceState.Racing || pickups == null) return;
            var dt = Time.fixedDeltaTime;
            FeedbackRemaining = Mathf.Max(0, FeedbackRemaining - dt);
            for (var i = 0; i < inventories.Length; i++)
            {
                inventories[i].Tick(dt);
                if (pendingUse[i]) TryUse(i);
                pendingUse[i] = false;
                shields[i].gameObject.SetActive(inventories[i].ShieldRemaining > 0);
            }
            for (var p = 0; p < pickups.Length; p++)
            {
                if (pickupTimers[p] > 0f)
                {
                    pickupTimers[p] -= dt;
                    if (pickupTimers[p] <= 0f) pickups[p].gameObject.SetActive(true);
                    continue;
                }
                pickups[p].Rotate(0, 50f * dt, 0, Space.World);
                // Rotate arbitration priority deterministically; simultaneous pickup overlaps are not player-biased.
                for (var step = 0; step < race.RacerCount; step++)
                {
                    var i = (step + p) % race.RacerCount;
                    if (race.HasFinished(i) || inventories[i].Held != RaceItem.None || inventories[i].Cooldown > 0) continue;
                    if ((race.Racers[i].transform.position - pickups[p].position).sqrMagnitude > 2.4f) continue;
                    if (!inventories[i].TryCollect(NextItem())) continue;
                    pickupTimers[p] = pickupRespawnSeconds; pickups[p].gameObject.SetActive(false); PickupsCollected++;
                    if (i == race.PlayerIndex) Notify("Item collected — F / LB to use", pickupSound);
                    break;
                }
            }
            TickTraps(dt);
        }

        public bool TryUse(int index)
        {
            if (race.State != RaceState.Racing || race.HasFinished(index)) return false;
            var inventory = inventories[index];
            var held = inventory.Held;
            if (held == RaceItem.None || inventory.Cooldown > 0) return false;
            var walker = race.Racers[index];
            if (!walker.IsGrounded) return false;
            if (held == RaceItem.TeaBoost && !walker.TryApplyTrackBoost(7f, 1.7f)) return false;
            if (held == RaceItem.WoolTrap && !DropTrap(index)) return false;
            if (!inventory.TryConsume(held)) return false;
            ItemsUsed++;
            if (index == race.PlayerIndex) Notify(held == RaceItem.TeaBoost ? "TEA BOOST!"
                : held == RaceItem.Umbrella ? "UMBRELLA UP — one hit blocked" : "WOOL DOWN — mind the knitting!", useSound);
            return true;
        }

        private bool DropTrap(int owner)
        {
            for (var i = 0; i < traps.Length; i++)
            {
                if (traps[i].remaining > 0f) continue;
                var walker = race.Racers[owner];
                var origin = walker.transform.position - walker.transform.forward * 2.6f;
                if (!Physics.Raycast(origin + Vector3.up * 2f, Vector3.down, out var hit, 5f,
                    Physics.DefaultRaycastLayers & ~(1 << walker.gameObject.layer), QueryTriggerInteraction.Ignore) || hit.normal.y < .7f) return false;
                traps[i].visual.position = hit.point + Vector3.up * .18f;
                traps[i].remaining = trapLifetime; traps[i].age = 0f; traps[i].owner = owner;
                traps[i].visual.gameObject.SetActive(true);
                return true;
            }
            return false;
        }

        private void TickTraps(float dt)
        {
            for (var t = 0; t < traps.Length; t++)
            {
                if (traps[t].remaining <= 0f) continue;
                traps[t].remaining -= dt; traps[t].age += dt;
                if (traps[t].remaining <= 0f) { traps[t].visual.gameObject.SetActive(false); continue; }
                if (traps[t].age < .6f) continue;
                for (var i = 0; i < race.RacerCount; i++)
                {
                    var walker = race.Racers[i];
                    if (race.HasFinished(i) || !walker.IsGrounded || walker.ItemProtectionRemaining > 0f
                        || (i == traps[t].owner && traps[t].age < 1.5f)) continue;
                    var gap = walker.transform.position - traps[t].visual.position;
                    if (Mathf.Abs(gap.y) > 1.8f) continue;
                    gap.y = 0;
                    if (gap.sqrMagnitude > 2.25f) continue;
                    var blocked = inventories[i].TryBlock();
                    if (!blocked && !walker.TryApplyItemSlow(trapSlowSeconds)) continue;
                    TrapHits++; traps[t].remaining = 0f; traps[t].visual.gameObject.SetActive(false);
                    if (i == race.PlayerIndex) Notify(blocked ? "UMBRELLA BLOCKED THE WOOL" : "TANGLED!", hitSound);
                    break;
                }
            }
        }

        public bool HasTrapNear(Vector3 position, float radius)
        {
            for (var i = 0; i < traps.Length; i++)
                if (traps[i].remaining > 0f && (traps[i].visual.position - position).sqrMagnitude < radius * radius) return true;
            return false;
        }

        public bool HasPickupAhead(Vector3 position, Vector3 forward, float range)
        {
            if (pickups == null) return false;
            var right = Vector3.Cross(Vector3.up, forward);
            for (var i = 0; i < pickups.Length; i++)
            {
                if (pickupTimers[i] > 0f) continue;
                var gap = pickups[i].position - position;
                var ahead = Vector3.Dot(gap, forward);
                if (ahead > 28f && ahead < range && Mathf.Abs(Vector3.Dot(gap, right)) < 3f) return true;
            }
            return false;
        }

        private RaceItem NextItem()
        {
            randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
            return (RaceItem)(1 + randomState % 3);
        }
        private void Notify(string message, AudioClip clip)
        { LastFeedback = message; FeedbackRemaining = 2f; feedback.PlayOneShot(clip); }
        private void ResetItems()
        {
            randomState = 7243; PickupsCollected = ItemsUsed = TrapHits = 0;
            for (var i = 0; i < inventories.Length; i++) { inventories[i].Reset(); pendingUse[i] = false; }
            if (pickups != null) for (var i = 0; i < pickups.Length; i++) { pickupTimers[i] = 0; pickups[i].gameObject.SetActive(true); }
            for (var i = 0; i < traps.Length; i++) { traps[i].remaining = 0; if (traps[i].visual != null) traps[i].visual.gameObject.SetActive(false); }
            if (shields != null) for (var i = 0; i < shields.Length; i++) if (shields[i] != null) shields[i].gameObject.SetActive(false);
        }
        private static Transform Primitive(string title, PrimitiveType type, Material material, Transform parent)
        {
            var obj = GameObject.CreatePrimitive(type); obj.name = title; Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent, false); obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj.transform;
        }
        private static Material CreateMaterial(string title, Color colour)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title };
            material.SetColor("_BaseColor", colour); material.SetFloat("_Smoothness", .35f);
            return material;
        }
        private static AudioClip CreateCue(string title, float frequency)
        {
            const int rate = 22050; var samples = new float[3307];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = (float)i / rate; var envelope = Mathf.Sin(Mathf.PI * i / samples.Length);
                samples[i] = Mathf.Sin(t * frequency * Mathf.PI * 2) * envelope * .4f;
            }
            var clip = AudioClip.Create(title, samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }
        private void OnDestroy()
        {
            if (race != null) race.RaceReset -= ResetItems;
            if (worldRoot != null) Destroy(worldRoot.gameObject);
            Destroy(pickupMaterial); Destroy(trapMaterial); Destroy(shieldMaterial);
            Destroy(pickupSound); Destroy(useSound); Destroy(hitSound);
        }
    }
}
