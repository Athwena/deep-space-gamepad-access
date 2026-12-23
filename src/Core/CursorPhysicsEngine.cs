using System;
using System.Collections.Generic;

namespace DeepSpaceGamepadAccess.Core
{
    public struct SnapTarget
    {
        public string Id;
        public Vector2D Center;
        public float Radius;
        public float Weight; // Higher weight = stronger pull

        public SnapTarget(string id, Vector2D center, float radius = 24f, float weight = 1f)
        {
            Id = id;
            Center = center;
            Radius = radius;
            Weight = weight;
        }
    }

    public class CursorPhysicsEngine
    {
        public Vector2D Position { get; set; }
        public Vector2D LastPosition { get; private set; }
        public Vector2D Delta => Position - LastPosition;

        // Settings
        public float BaseSpeed { get; set; } = 650f; // Pixels per second at 1080p for fluid responsive navigation
        public float Deadzone { get; set; } = 0.16f;
        public float CurveExponent { get; set; } = 1.22f;
        public float VelocitySmoothing { get; set; } = 28f; // Frame-rate independent exponential smoothing
        public float PrecisionMultiplier { get; set; } = 0.35f;
        public float BoostMultiplier { get; set; } = 2.2f;
        public float SnapStrength { get; set; } = 0.0f; // 0.0 to 1.0

        private Vector2D _smoothedVelocity = Vector2D.Zero;

        public float ScreenWidth { get; set; } = 1920f;
        public float ScreenHeight { get; set; } = 1080f;

        public CursorPhysicsEngine(float startX = 960f, float startY = 540f)
        {
            Position = new Vector2D(startX, startY);
            LastPosition = Position;
        }

        public void SetScreenBounds(float width, float height)
        {
            ScreenWidth = Math.Max(100f, width);
            ScreenHeight = Math.Max(100f, height);
            ClampPosition();
        }

        public void ResetPosition(float x, float y)
        {
            Position = new Vector2D(x, y);
            LastPosition = Position;
            _smoothedVelocity = Vector2D.Zero;
            ClampPosition();
        }

        public void Update(Vector2D rawStick, bool isPrecision, bool isBoost, float deltaTime, IReadOnlyList<SnapTarget>? snapTargets = null)
        {
            LastPosition = Position;
            if (deltaTime <= 0f) return;

            float mag = rawStick.Magnitude;
            Vector2D targetVelocity = Vector2D.Zero;
            if (mag > Deadzone)
            {
                // Remap stick magnitude smoothly outside deadzone: 0 to 1
                float remapped = (mag - Deadzone) / (1f - Deadzone);
                remapped = Math.Clamp(remapped, 0f, 1f);

                // Smooth micro-control + rapid travel curve
                float curvedSpeed = (float)Math.Pow(remapped, CurveExponent);
                float speed = BaseSpeed * curvedSpeed;

                if (isPrecision) speed *= PrecisionMultiplier;
                else if (isBoost) speed *= BoostMultiplier;

                targetVelocity = rawStick.Normalized * speed;
            }

            if (VelocitySmoothing > 0f)
            {
                float rate = mag > Deadzone ? VelocitySmoothing : VelocitySmoothing * 1.4f;
                float blend = 1f - (float)Math.Exp(-rate * Math.Min(deltaTime, 0.08f));
                _smoothedVelocity = new Vector2D(
                    _smoothedVelocity.X + (targetVelocity.X - _smoothedVelocity.X) * blend,
                    _smoothedVelocity.Y + (targetVelocity.Y - _smoothedVelocity.Y) * blend);

                if (mag <= Deadzone && _smoothedVelocity.Magnitude < 6f)
                {
                    _smoothedVelocity = Vector2D.Zero;
                }
            }
            else
            {
                _smoothedVelocity = targetVelocity;
            }

            if (_smoothedVelocity.Magnitude < 1e-4f)
            {
                return;
            }

            Vector2D movement = _smoothedVelocity * deltaTime;
            if (snapTargets != null && snapTargets.Count > 0 && SnapStrength > 1e-4f)
            {
                movement = ApplyMagneticAssistance(Position, movement, snapTargets, deltaTime);
            }

            Position += movement;
            ClampPosition();
        }

        private Vector2D ApplyMagneticAssistance(Vector2D currentPos, Vector2D movement, IReadOnlyList<SnapTarget> targets, float deltaTime)
        {
            SnapTarget? bestTarget = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                float dist = Vector2D.Distance(currentPos, target.Center);
                if (dist <= target.Radius && dist < bestDist)
                {
                    bestDist = dist;
                    bestTarget = target;
                }
            }

            if (bestTarget.HasValue)
            {
                var target = bestTarget.Value;
                // Magnetic damping: Slow down cursor inside target
                float factor = 1f - (SnapStrength * 0.5f);
                Vector2D modifiedMovement = movement * factor;

                // Subtle magnetic pull towards center
                Vector2D pullDir = (target.Center - currentPos);
                float pullDist = pullDir.Magnitude;
                if (pullDist > 1e-3f)
                {
                    float pullMag = Math.Min(pullDist, (target.Radius - pullDist) * SnapStrength * 2f * deltaTime);
                    modifiedMovement += pullDir.Normalized * pullMag;
                }
                return modifiedMovement;
            }

            return movement;
        }

        private void ClampPosition()
        {
            float x = Math.Clamp(Position.X, 0f, ScreenWidth);
            float y = Math.Clamp(Position.Y, 0f, ScreenHeight);
            Position = new Vector2D(x, y);
        }
    }
}
