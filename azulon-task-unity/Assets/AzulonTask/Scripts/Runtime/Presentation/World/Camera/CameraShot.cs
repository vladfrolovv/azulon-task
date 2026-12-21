using UnityEngine;

namespace AzulonTask.World
{
    /// <summary>A camera framing that the <see cref="CameraRig"/> evaluates every frame, so it can follow moving things.</summary>
    public abstract class CameraShot
    {
        public abstract CameraPose Evaluate(Camera camera, float time);
    }

    /// <summary>Where the camera is, where it looks and how wide.</summary>
    public readonly struct CameraPose
    {
        public CameraPose(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            Position = position;
            Rotation = rotation;
            FieldOfView = fieldOfView;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float FieldOfView { get; }

        public static CameraPose LookAt(Vector3 position, Vector3 target, float fieldOfView) =>
            new(position, Quaternion.LookRotation(target - position, Vector3.up), fieldOfView);
    }
}
