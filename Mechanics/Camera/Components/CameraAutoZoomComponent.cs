namespace ECS_Base.Mechanics.Camera.Components
{
    /// <summary>
    /// Opt-in dynamic zoom for <see cref="Systems.CameraSystem"/> (put it on the camera entity). Without it the
    /// camera keeps whatever zoom the prototype (or the mouse wheel) sets. Each frame the zoom eases toward:
    /// <see cref="WideZoom"/> while the target moves faster than <see cref="WideSpeed"/> horizontally or is above
    /// <see cref="WideAboveY"/>; else <see cref="CloseZoom"/> inside the close region; else <see cref="BaseZoom"/>.
    /// Never zooms on vertical jumps/falls.
    /// </summary>
    public struct CameraAutoZoomComponent
    {
        public float BaseZoom;
        public float WideZoom;
        public float WideSpeed;
        public float WideAboveY;
        public float CloseZoom;
        public float CloseMinX, CloseMaxX, CloseMinY, CloseMaxY;
        /// <summary>Ease rate per second (slow = smooth, no jarring jump jerks).</summary>
        public float Rate;

        /// <summary>Hike's tuning (the old built-in behaviour): wide on fast launches / the summit, close in the crystal cavern.</summary>
        public static CameraAutoZoomComponent Hike => new CameraAutoZoomComponent
        {
            BaseZoom = 0.95f,
            WideZoom = 0.78f,
            WideSpeed = 460f,
            WideAboveY = -1200f,
            CloseZoom = 1.10f,
            CloseMinX = 1700f,
            CloseMaxX = float.MaxValue,
            CloseMinY = -300f,
            CloseMaxY = 380f,
            Rate = 0.9f,
        };

        public readonly float TargetFor(float x, float y, float horizontalSpeed)
        {
            if (horizontalSpeed > WideSpeed || y < WideAboveY) return WideZoom;
            if (x > CloseMinX && x < CloseMaxX && y > CloseMinY && y < CloseMaxY) return CloseZoom;
            return BaseZoom;
        }
    }
}
