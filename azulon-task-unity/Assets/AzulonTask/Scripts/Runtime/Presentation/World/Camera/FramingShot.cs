using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>
    /// Looks from a fixed angle and backs off just far enough that every point of interest fits on screen with a margin.
    /// Used for packing: the open cargo box and the pile together.
    /// </summary>
    public sealed class FramingShot : CameraShot
    {
        private readonly Func<IReadOnlyList<Vector3>> _points;
        private readonly Quaternion _rotation;
        private readonly float _fieldOfView;
        private readonly Vector2 _margin;
        private readonly Vector2 _screenShift;

        /// <param name="points">World points that must stay visible; read every frame.</param>
        /// <param name="yaw">Camera heading in degrees (0 looks along +Z).</param>
        /// <param name="pitch">Degrees down from the horizon.</param>
        /// <param name="margin">Free share of the screen kept at each edge (x left/right, y top/bottom).</param>
        /// <param name="screenShift">Moves the framed content on screen, in screen halves (x right, y up).</param>
        public FramingShot(Func<IReadOnlyList<Vector3>> points, float yaw, float pitch, float fieldOfView, Vector2 margin, Vector2 screenShift)
        {
            _points = points;
            _rotation = Quaternion.Euler(pitch, yaw, 0f);
            _fieldOfView = fieldOfView;
            _margin = margin;
            _screenShift = screenShift;
        }

        public override CameraPose Evaluate(Camera camera, float time)
        {
            var points = _points();
            var forward = _rotation * Vector3.forward;
            var right = _rotation * Vector3.right;
            var up = _rotation * Vector3.up;

            // Centre of the points in the camera's screen plane.
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var depthSum = 0f;
            foreach (var point in points)
            {
                var screen = new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, up));
                min = Vector2.Min(min, screen);
                max = Vector2.Max(max, screen);
                depthSum += Vector3.Dot(point, forward);
            }

            var center = (min + max) * 0.5f;
            var focus = right * center.x + up * center.y + forward * (depthSum / Mathf.Max(1, points.Count));

            var tanV = Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad);
            var tanH = tanV * (camera ? camera.aspect : 16f / 9f);
            var usableH = tanH * (1f - 2f * _margin.x);
            var usableV = tanV * (1f - 2f * _margin.y);
            var distance = 1f;
            foreach (var point in points)
            {
                var relative = point - focus;
                var x = Mathf.Abs(Vector3.Dot(relative, right));
                var y = Mathf.Abs(Vector3.Dot(relative, up));
                var z = Vector3.Dot(relative, forward);
                distance = Mathf.Max(distance, x / usableH - z, y / usableV - z);
            }

            // Shift the content on screen by moving the camera the opposite way.
            var position = focus - forward * distance
                           - right * (_screenShift.x * tanH * distance)
                           - up * (_screenShift.y * tanV * distance);
            return new CameraPose(position, _rotation, _fieldOfView);
        }
    }
}
