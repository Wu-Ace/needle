using UnityEngine;

namespace NeedleInAHaystack
{
    public sealed class CozyWeatherHazardBridge : MonoBehaviour
    {
        private WindZone wind;

        public void Apply(WeatherHazardDirector source, float rainfall)
        {
            if (!source) return;
            if (!wind)
            {
                var windObject = new GameObject("Independent Wind");
                windObject.transform.SetParent(transform, false);
                wind = windObject.AddComponent<WindZone>();
                wind.mode = WindZoneMode.Directional;
            }
            Vector3 direction = source.WindDirection;
            float amount = WeatherHazardDirector.NormalizeWindForPresentation(source.CurrentWindStrength);
            wind.windMain = amount;
            wind.windTurbulence = amount * .4f;
            wind.windPulseMagnitude = amount * .25f;
            if (direction.sqrMagnitude > .001f) wind.transform.rotation = Quaternion.LookRotation(direction);
            Shader.SetGlobalVector("_IndependentWeatherWind", new Vector4(direction.x, direction.y, direction.z, amount));
        }

        public void ResetImmediately()
        {
            if (wind)
            {
                wind.windMain = 0;
                wind.windTurbulence = 0;
                wind.windPulseMagnitude = 0;
            }
            Shader.SetGlobalVector("_IndependentWeatherWind", Vector4.zero);
        }
    }
}
