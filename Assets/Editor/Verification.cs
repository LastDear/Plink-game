using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Plink.Editor
{
    [InitializeOnLoad]
    internal static class Verification
    {
        static Verification()
        {
            if (Environment.GetCommandLineArgs().Contains("-plinkVerify"))
                EditorApplication.playModeStateChanged += OnState;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Plink.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode)
                return;

            EditorApplication.update += WhenReady;
        }

        private static void WhenReady()
        {
            PlinkGame game = Object.FindAnyObjectByType<PlinkGame>();
            if (game == null || !game.Ready)
                return;

            EditorApplication.update -= WhenReady;
            try
            {
                game.Muted = true;
                int cells = game.Counts.Length;
                Require(cells == 9, "Expected 9 cells");

                Vector2 spawn = game.Board.SpawnPoint;
                var pegs = game.Board.Obstacles.GetComponentsInChildren<CircleCollider2D>();
                var rows = pegs.GroupBy(peg => peg.transform.position.y).OrderByDescending(row => row.Key).ToArray();
                Require(rows.Length == 8 && rows.Select(row => row.Count()).SequenceEqual(Enumerable.Range(1, 8)),
                    "Pyramid must grow from one peg to eight");
                Require(Mathf.Approximately(rows[0].Single().transform.position.x, spawn.x),
                    "The first peg is not directly below the spawn");
                game.Selected = 0;
                for (int ball = 0; ball < 3; ball++)
                    Require(game.Drop(), "Could not launch a targeted ball for the spawn check");
                game.Selected = -1;
                for (int ball = 0; ball < 3; ball++)
                    Require(game.Drop(), "Could not launch a free ball for the spawn check");
                var released = Object.FindObjectsByType<BallFeedback>(FindObjectsSortMode.None);
                Require(released.Length == 6 &&
                    released.All(ball => ball.GetComponent<Rigidbody2D>().position == spawn),
                    "Balls did not spawn at the same point");
                Require(released.All(ball =>
                {
                    Vector2 speed = ball.GetComponent<Rigidbody2D>().linearVelocity;
                    return speed.y < 0 && Mathf.Abs(speed.x) <= -speed.y * 0.18f;
                }), "Release should be within 11 degrees of vertical");
                Require(released.Select(ball => ball.GetComponentInChildren<SpriteRenderer>().color).Distinct().Count() == 6,
                    "Expected six different ball colors");
                game.Clear();

                for (int i = 0; i < 12; i++)
                {
                    for (int cell = 0; cell < cells; cell++)
                    {
                        game.Selected = cell;
                        Require(game.Drop(), $"Cell {cell + 1} has no valid launch");
                        for (int t = 0; t < 17; t++)
                            game.AdvanceTick();
                    }
                }
                Drain(game);
                Debug.Log($"TARGETED {game.Targeted} misses={game.Misses} distribution={string.Join(",", game.Counts)}");
                Require(game.Targeted == 12 * cells && game.Misses == 0, "Targeting failed");
                Require(game.Counts.All(count => count == 12), "Target selection was not preserved per ball");

                Require(game.Drop(), "Could not launch a ball for the reset check");
                game.SetAutomatic(true);
                game.Clear();
                Require(game.Total == 0 && game.Counts.All(count => count == 0) &&
                    game.Active == 0 && !game.Automatic, "Clear did not reset the session");

                game.Selected = 0;
                game.SetAutomatic(true);
                for (int t = 0; t < 90; t++)
                    game.AdvanceTick();
                game.SetAutomatic(false);
                Require(game.Total + game.Active == 5, $"Auto cadence was {game.Total + game.Active} in 90 ticks");
                Drain(game);
                Require(game.Counts[0] == 5, "Auto mode missed its target");

                game.Clear();
                game.Selected = -1;
                for (int batch = 0; batch < 40; batch++)
                {
                    for (int ball = 0; ball < 25; ball++)
                    {
                        Require(game.Drop(), "Could not launch a free ball");
                        for (int t = 0; t < 7; t++)
                            game.AdvanceTick();
                    }
                    Drain(game);
                }
                Debug.Log($"FREE {game.Total} distribution={string.Join(",", game.Counts)}");
                Require(game.Total == 1000, "Free drops were lost");
                Require(game.Counts[4] > game.Counts[0] * 2 && game.Counts[4] > game.Counts[8] * 2, "Free drops did not favor the center");

                game.Clear();
                Require(game.Drop(), "Could not launch a ball for the stall check");
                Rigidbody2D stoppedBall = Object.FindAnyObjectByType<BallFeedback>().GetComponent<Rigidbody2D>();
                CircleCollider2D firstPeg = game.Board.Obstacles.GetComponentInChildren<CircleCollider2D>();
                float top = firstPeg.bounds.max.y + stoppedBall.GetComponent<CircleCollider2D>().radius;
                stoppedBall.position = new Vector2(firstPeg.transform.position.x, top);
                stoppedBall.linearVelocity = Vector2.zero;
                Drain(game);
                Require(game.Total == 1, "The stalled ball did not reach a cell");
                Debug.Log("PLINK STALL RECOVERY PASSED");

                Debug.Log("PLINK VERIFICATION PASSED");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void Drain(PlinkGame game)
        {
            for (int t = 0; t < 1500 && game.Active > 0; t++)
                game.AdvanceTick();
            Require(game.Active == 0, "Balls remained active");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
