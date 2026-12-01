using UnityEngine;

namespace Plink
{
    public sealed class PlinkBoard : MonoBehaviour
    {
        [SerializeField] private Transform obstacles;
        [SerializeField] private Transform pockets;
        [SerializeField] private Transform launchLine;

        public Transform Obstacles => obstacles;
        public int CellCount => pockets.childCount;
        public Vector3 SpawnPoint => launchLine.position;
        public float Left => pockets.GetChild(0).position.x - CellWidth * 0.5f;
        public float Right => pockets.GetChild(CellCount - 1).position.x + CellWidth * 0.5f;
        public float LandingY => pockets.position.y;
        public float CellWidth => pockets.GetChild(1).position.x - pockets.GetChild(0).position.x;
        public Vector3 CellPosition(int cell) => pockets.GetChild(cell).position;

        public int CellAt(float x)
        {
            return Mathf.Clamp(Mathf.FloorToInt((x - Left) / CellWidth), 0, CellCount - 1);
        }

        public float DistanceFromDivider(float x)
        {
            return CellWidth * 0.5f - Mathf.Abs(x - CellPosition(CellAt(x)).x);
        }

        public void Configure(Transform obstacleRoot, Transform pocketRoot, Transform start)
        {
            obstacles = obstacleRoot;
            pockets = pocketRoot;
            launchLine = start;
        }
    }
}
