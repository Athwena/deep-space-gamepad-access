using System;
using System.Collections.Generic;

namespace DeepSpaceGamepadAccess.Core
{
    public enum NavigationDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    public struct NavNode
    {
        public string Id;
        public Vector2D Position;

        public NavNode(string id, Vector2D pos)
        {
            Id = id;
            Position = pos;
        }

        public NavNode(string id, float x, float y)
        {
            Id = id;
            Position = new Vector2D(x, y);
        }
    }

    public static class GridNavigationSolver
    {
        public static Vector2D GetDirectionVector(NavigationDirection direction)
        {
            return direction switch
            {
                NavigationDirection.Up => new Vector2D(0f, 1f),
                NavigationDirection.Down => new Vector2D(0f, -1f),
                NavigationDirection.Left => new Vector2D(-1f, 0f),
                NavigationDirection.Right => new Vector2D(1f, 0f),
                _ => Vector2D.Zero
            };
        }

        /// <summary>
        /// Finds the best neighbor node in the given direction from current position.
        /// Uses directional cone and distance weighted scoring.
        /// </summary>
        public static NavNode? FindNext(Vector2D currentPos, NavigationDirection direction, IReadOnlyList<NavNode> nodes, float angleWeight = 2.0f)
        {
            if (nodes == null || nodes.Count == 0) return null;

            Vector2D dirVec = GetDirectionVector(direction);
            NavNode? bestNode = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                Vector2D diff = node.Position - currentPos;
                float dist = diff.Magnitude;

                // Ignore virtually coincident nodes
                if (dist < 1.0f) continue;

                Vector2D diffNorm = diff.Normalized;
                float dot = Vector2D.Dot(dirVec, diffNorm);

                // Must be forward in the general direction (cone angle: dot > 0.38, approx 67 degrees)
                if (dot <= 0.38f) continue;

                // Penalize deviation from primary direction
                // dot = 1 (straight): penalty = 1; dot = 0.5 (60 deg): penalty = 1 + 0.5 * angleWeight
                float anglePenalty = 1.0f + (1.0f - dot) * angleWeight;
                float score = dist * anglePenalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestNode = node;
                }
            }

            return bestNode;
        }
    }
}
