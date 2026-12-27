namespace ECS_Base.Mechanics.Camera.Components
{
    /// <summary>
    /// World singleton (optional): every <see cref="Systems.CameraShakeSystem.TriggerShake"/> in this world is multiplied by
    /// <see cref="Scale"/> (a SCREEN SHAKE setting: 0 = off). Worlds without it shake at full strength.
    /// </summary>
    public struct CameraShakeScaleComponent
    {
        public float Scale;
        public CameraShakeScaleComponent(float scale) { Scale = scale; }
    }
}
