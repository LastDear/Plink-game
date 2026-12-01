using System.Collections.Generic;
using UnityEngine;

namespace Plink
{
    public sealed class PlinkGame : MonoBehaviour
    {
        [SerializeField] private PlinkBoard board;
        [SerializeField] private Rigidbody2D ballPrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip landClip;
        [SerializeField] private ParticleSystem hitEffect;
        [SerializeField] private ParticleSystem landEffect;

        private const int DropsPerSecond = 5;
        private static readonly Color32[] BallColors =
        {
            new(221, 78, 64, 255), new(51, 112, 195, 255), new(21, 148, 106, 255),
            new(229, 154, 38, 255), new(139, 84, 180, 255), new(213, 94, 146, 255)
        };

        private sealed class Flight
        {
            public Rigidbody2D Body;
            public int Target;
            public FallProgress Progress;
        }

        private readonly List<Flight> flights = new();
        private LaunchPlanner planner;
        private SimulationMode2D previousMode;
        private float clock;
        private int ticksUntilDrop;
        private int nextColor;
        private float lastHitSound = -1f;

        public PlinkBoard Board => board;
        public int[] Counts { get; private set; }
        public int Selected { get; set; } = -1;
        public int LastCell { get; private set; } = -1;
        public int Total { get; private set; }
        public int Targeted { get; private set; }
        public int Misses { get; private set; }
        public int Active => flights.Count;
        public bool Ready => planner != null;
        public bool Automatic { get; private set; }
        public bool Muted
        {
            get => audioSource.mute;
            set => audioSource.mute = value;
        }
        public string Error { get; private set; }

        public void Configure(PlinkBoard layout, Rigidbody2D ball, AudioSource source,
            AudioClip hit, AudioClip land, ParticleSystem spark, ParticleSystem burst)
        {
            board = layout;
            ballPrefab = ball;
            audioSource = source;
            hitClip = hit;
            landClip = land;
            hitEffect = spark;
            landEffect = burst;
        }

        private void Awake()
        {
            Counts = new int[board.CellCount];
            previousMode = Physics2D.simulationMode;
            Physics2D.simulationMode = SimulationMode2D.Script;
        }

        private void Start()
        {
            planner = new LaunchPlanner(board, ballPrefab);
        }

        private void OnDestroy()
        {
            Physics2D.simulationMode = previousMode;
        }

        private void Update()
        {
            clock += Mathf.Min(Time.deltaTime, 0.10f);
            while (clock >= LaunchPlanner.Step)
            {
                clock -= LaunchPlanner.Step;
                AdvanceTick();
            }
        }

        public void SetAutomatic(bool enabled)
        {
            Automatic = enabled;
            ticksUntilDrop = 0;
        }

        public void AdvanceTick()
        {
            if (Automatic && ticksUntilDrop-- == 0)
            {
                Drop();
                ticksUntilDrop = LaunchPlanner.TicksPerSecond / DropsPerSecond - 1;
            }

            Physics2D.Simulate(LaunchPlanner.Step);
            for (int index = flights.Count - 1; index >= 0; index--)
            {
                Flight flight = flights[index];
                Vector2 point = flight.Body.position;
                if (point.y > board.LandingY)
                {
                    flight.Progress.KeepFalling(flight.Body, board.SpawnPoint.x);
                    continue;
                }

                int cell = board.CellAt(point.x);
                Counts[cell]++;
                Total++;
                LastCell = cell;
                if (flight.Target >= 0)
                {
                    Targeted++;
                    if (flight.Target != cell)
                        Misses++;
                }

                Emit(landEffect, point);
                if (!Muted)
                    audioSource.PlayOneShot(landClip, 0.45f);
                RemoveFlight(index);
            }
        }

        public bool Drop()
        {
            if (!Ready || flights.Count >= 64)
                return false;

            int target = Selected;
            Vector2 speed;
            if (target < 0)
            {
                speed = planner.FreeSpeed();
            }
            else if (!planner.TryTake(target, out speed))
            {
                Error = "Для этой ячейки не найден запуск";
                return false;
            }

            Error = null;
            Vector3 spawn = board.SpawnPoint;
            Rigidbody2D body = Instantiate(ballPrefab, spawn, Quaternion.identity);
            LaunchPlanner.Release(body, speed);
            body.GetComponent<BallFeedback>().Bind(this);
            Color color = BallColors[nextColor];
            nextColor = (nextColor + 1) % BallColors.Length;
            body.GetComponentInChildren<SpriteRenderer>().color = color;
            TrailRenderer trail = body.GetComponent<TrailRenderer>();
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            flights.Add(new Flight { Body = body, Target = target, Progress = new FallProgress(spawn.y) });
            return true;
        }

        public void Clear()
        {
            SetAutomatic(false);
            for (int index = flights.Count - 1; index >= 0; index--)
                RemoveFlight(index);

            System.Array.Clear(Counts, 0, Counts.Length);
            Total = 0;
            Targeted = 0;
            Misses = 0;
            LastCell = -1;
            Error = null;
            nextColor = 0;
        }

        public void PegHit(Vector2 point)
        {
            Emit(hitEffect, point);
            if (!Muted && Time.time > lastHitSound + 0.05f)
            {
                lastHitSound = Time.time;
                audioSource.PlayOneShot(hitClip, 0.28f);
            }
        }

        private void RemoveFlight(int index)
        {
            Rigidbody2D body = flights[index].Body;
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
            flights.RemoveAt(index);
        }

        private void Emit(ParticleSystem prefab, Vector2 point)
        {
            Instantiate(prefab, new Vector3(point.x, point.y, -0.05f), Quaternion.identity);
        }
    }
}
