using System.Collections.Generic;
using UnityEngine;

namespace Vetanova.Game.World
{
    /// <summary>
    /// Sunlight that tints through the day (morning, noon, sunset), dims for rain,
    /// and a few toy cars driving around so the city feels alive.
    /// </summary>
    public sealed class Ambience : MonoBehaviour
    {
        private Light _sun;
        private Camera _cam;
        private float _dayProgress = 0.35f;
        private bool _raining;
        private readonly List<(Transform car, Vector3 from, Vector3 to, float speed)> _cars = new List<(Transform, Vector3, Vector3, float)>();
        private readonly List<Transform> _rain = new List<Transform>();
        private Transform _rainRoot;

        private static readonly Color Morning = new Color(1f, 0.86f, 0.70f);
        private static readonly Color Noon = new Color(1f, 0.98f, 0.92f);
        private static readonly Color Sunset = new Color(1f, 0.66f, 0.48f);
        private static readonly Color SkyDay = new Color(0.80f, 0.91f, 1f);
        private static readonly Color SkySunset = new Color(0.98f, 0.82f, 0.72f);
        private static readonly Color SkyRain = new Color(0.66f, 0.72f, 0.80f);

        public static Ambience Create(Camera cam, CityBuilder city)
        {
            var go = new GameObject("Ambience");
            var a = go.AddComponent<Ambience>();
            a._cam = cam;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(go.transform, false);
            a._sun = sunGo.AddComponent<Light>();
            a._sun.type = LightType.Directional;
            a._sun.shadows = LightShadows.Soft;
            a._sun.shadowStrength = 0.35f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.74f);

            var carColors = new[] { Palette.Red, Palette.Sky, Palette.Yellow, Palette.White };
            for (int i = 0; i < city.CarLanes.Count; i++)
            {
                var lane = city.CarLanes[i];
                var car = new GameObject("Car").transform;
                car.SetParent(go.transform, false);
                var color = carColors[i % carColors.Length];
                LowPoly.Box("Body", car, color, new Vector3(0, 0.12f, 0), new Vector3(0.7f, 0.35f, 1.3f));
                LowPoly.Box("Cabin", car, Palette.Sky, new Vector3(0, 0.47f, -0.05f), new Vector3(0.6f, 0.3f, 0.7f));
                for (int w = 0; w < 4; w++)
                    LowPoly.Box("Wheel", car, Palette.Road * 0.6f + new Color(0, 0, 0, 0.4f), new Vector3(w < 2 ? -0.34f : 0.34f, 0, w % 2 == 0 ? -0.4f : 0.4f), new Vector3(0.12f, 0.24f, 0.24f));
                float start = i * 0.27f;
                car.position = Vector3.Lerp(lane[0], lane[1], start);
                car.rotation = Quaternion.LookRotation(lane[1] - lane[0]);
                a._cars.Add((car, lane[0], lane[1], 2.2f + i * 0.4f));
            }

            a._rainRoot = new GameObject("Rain").transform;
            a._rainRoot.SetParent(go.transform, false);
            var rng = new System.Random(5);
            for (int i = 0; i < 140; i++)
            {
                var drop = LowPoly.Box("Drop", a._rainRoot, new Color(0.75f, 0.85f, 1f), Vector3.zero, new Vector3(0.03f, 0.45f, 0.03f)).transform;
                drop.position = new Vector3((float)rng.NextDouble() * 28f - 14f, (float)rng.NextDouble() * 10f, (float)rng.NextDouble() * 28f - 14f);
                a._rain.Add(drop);
            }
            a._rainRoot.gameObject.SetActive(false);
            a.Apply();
            return a;
        }

        /// <summary>0 = opening time, 1 = closing time.</summary>
        public void SetDayProgress(float t)
        {
            _dayProgress = Mathf.Clamp01(t);
            Apply();
        }

        public void SetRain(bool on)
        {
            if (_raining == on) return;
            _raining = on;
            _rainRoot.gameObject.SetActive(on);
            Apply();
        }

        private void Apply()
        {
            float t = _dayProgress;
            Color light = t < 0.4f ? Color.Lerp(Morning, Noon, t / 0.4f) : Color.Lerp(Noon, Sunset, Mathf.InverseLerp(0.6f, 1f, t));
            float elevation = Mathf.Lerp(25f, 60f, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI));
            _sun.transform.rotation = Quaternion.Euler(elevation, Mathf.Lerp(-30f, 210f, t) * 0.4f + 20f, 0);
            Color sky = Color.Lerp(SkyDay, SkySunset, Mathf.InverseLerp(0.7f, 1f, t));
            if (_raining)
            {
                light = Color.Lerp(light, new Color(0.6f, 0.65f, 0.75f), 0.6f);
                sky = SkyRain;
            }
            _sun.color = light;
            _sun.intensity = _raining ? 0.75f : 1.1f;
            if (_cam != null) _cam.backgroundColor = sky;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _cars.Count; i++)
            {
                var (car, from, to, speed) = _cars[i];
                car.position = Vector3.MoveTowards(car.position, to, speed * dt);
                if ((car.position - to).sqrMagnitude < 0.01f) car.position = from;
            }
            if (_raining)
            {
                foreach (var d in _rain)
                {
                    var p = d.position;
                    p.y -= 12f * dt;
                    if (p.y < 0f) p.y += 10f;
                    d.position = p;
                }
            }
        }
    }
}
