using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Plink
{
    internal sealed class LaunchPlanner
    {
        public const int TicksPerSecond = 90;
        public const float Step = 1f / TicksPerSecond;

        private const int TrialTicks = 10 * TicksPerSecond;
        private const int HorizontalSamples = 145;
        private const int VerticalSamples = 11;
        private const float MaxSideSpeed = 0.24f;
        private const float MinDownSpeed = 1.35f;
        private const float MaxDownSpeed = 2.15f;
        private readonly List<Vector2>[] speeds;
        private readonly int[] next;
        private readonly System.Random random = new(52643);

        public LaunchPlanner(PlinkBoard board, Rigidbody2D ballPrefab)
        {
            speeds = new List<Vector2>[board.CellCount];
            next = new int[board.CellCount];
            for (int cell = 0; cell < speeds.Length; cell++)
                speeds[cell] = new List<Vector2>();

            Scene preview = SceneManager.CreateScene("Launch preview",
                new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            try
            {
                GameObject obstacles = Object.Instantiate(board.Obstacles.gameObject,
                    board.Obstacles.position, board.Obstacles.rotation);
                obstacles.transform.localScale = board.Obstacles.lossyScale;
                SceneManager.MoveGameObjectToScene(obstacles, preview);

                Rigidbody2D probe = Object.Instantiate(ballPrefab);
                probe.gameObject.SetActive(false);
                SceneManager.MoveGameObjectToScene(probe.gameObject, preview);
                PhysicsScene2D simulation = preview.GetPhysicsScene2D();
                Vector2 spawn = board.SpawnPoint;

                for (int column = 0; column < HorizontalSamples; column++)
                for (int row = 0; row < VerticalSamples; row++)
                {
                    float side = Mathf.Lerp(-MaxSideSpeed, MaxSideSpeed, (float)column / (HorizontalSamples - 1));
                    float down = Mathf.Lerp(MinDownSpeed, MaxDownSpeed, (float)row / (VerticalSamples - 1));
                    Vector2 speed = new(side, -down);
                    probe.transform.SetPositionAndRotation(spawn, Quaternion.identity);
                    probe.gameObject.SetActive(true);
                    Release(probe, speed);
                    var progress = new FallProgress(spawn.y);

                    for (int step = 0; step < TrialTicks; step++)
                    {
                        simulation.Simulate(Step);
                        Vector2 position = probe.position;
                        if (position.y <= board.LandingY)
                        {
                            if (board.DistanceFromDivider(position.x) >= 0.15f)
                                speeds[board.CellAt(position.x)].Add(speed);
                            break;
                        }

                        progress.KeepFalling(probe, spawn.x);
                    }

                    probe.gameObject.SetActive(false);
                }

                foreach (List<Vector2> choices in speeds)
                {
                    choices.Sort((a, b) => Mathf.Abs(a.x).CompareTo(Mathf.Abs(b.x)));
                    if (choices.Count > 12)
                        choices.RemoveRange(12, choices.Count - 12);
                }
            }
            finally
            {
                SceneManager.UnloadSceneAsync(preview);
            }
        }

        public bool TryTake(int cell, out Vector2 speed)
        {
            List<Vector2> choices = speeds[cell];
            if (choices.Count == 0)
            {
                speed = Vector2.zero;
                return false;
            }

            speed = choices[next[cell]];
            next[cell] = (next[cell] + 1) % choices.Count;
            return true;
        }

        public Vector2 FreeSpeed()
        {
            float side = Mathf.Lerp(-MaxSideSpeed, MaxSideSpeed, (float)random.NextDouble());
            float down = Mathf.Lerp(MinDownSpeed, MaxDownSpeed, (float)random.NextDouble());
            return new Vector2(side, -down);
        }

        public static void Release(Rigidbody2D body, Vector2 speed)
        {
            body.angularVelocity = 0f;
            body.linearVelocity = speed;
            body.WakeUp();
        }
    }

    internal struct FallProgress
    {
        private float lowestY;
        private int ticksWithoutDescent;

        public FallProgress(float startY)
        {
            lowestY = startY;
            ticksWithoutDescent = 0;
        }

        public void KeepFalling(Rigidbody2D body, float centerX)
        {
            if (body.position.y < lowestY - 0.10f)
            {
                lowestY = body.position.y;
                ticksWithoutDescent = 0;
                return;
            }

            if (++ticksWithoutDescent < LaunchPlanner.TicksPerSecond)
                return;

            // An impulse dislodges a ball resting on a peg while leaving the collider in control.
            float direction = body.position.x > centerX ? -1f : 1f;
            body.AddForce(new Vector2(direction * 1.45f, -0.12f) * body.mass, ForceMode2D.Impulse);
            ticksWithoutDescent = 0;
        }
    }
}
