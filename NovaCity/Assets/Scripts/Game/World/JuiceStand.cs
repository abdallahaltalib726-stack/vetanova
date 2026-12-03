using UnityEngine;

namespace Vetanova.Game.World
{
    /// <summary>The 3D juice stand: counter, striped lemon awning, sign, jug and lemons.</summary>
    public sealed class JuiceStand : MonoBehaviour
    {
        private Transform _cupsStack;
        private Transform _posters;
        private Transform _soldOutSign;

        public static JuiceStand Build(Transform parent)
        {
            var root = new GameObject("Juice stand");
            root.transform.SetParent(parent, false);
            var s = root.AddComponent<JuiceStand>();
            var t = root.transform;

            // Counter faces local -z (towards the sidewalk).
            LowPoly.Box("Counter", t, Palette.Wood, new Vector3(0, 0, 0), new Vector3(1.9f, 0.9f, 0.9f));
            LowPoly.Box("Counter top", t, Palette.White, new Vector3(0, 0.9f, -0.05f), new Vector3(2.0f, 0.08f, 1.05f));
            LowPoly.Box("Front panel", t, Palette.Lemon, new Vector3(0, 0.15f, -0.46f), new Vector3(1.6f, 0.55f, 0.03f));
            // Posts
            LowPoly.Box("Post", t, Palette.White, new Vector3(-0.9f, 0.9f, 0.35f), new Vector3(0.1f, 1.1f, 0.1f));
            LowPoly.Box("Post", t, Palette.White, new Vector3(0.9f, 0.9f, 0.35f), new Vector3(0.1f, 1.1f, 0.1f));
            LowPoly.Box("Post", t, Palette.White, new Vector3(-0.9f, 0.9f, -0.35f), new Vector3(0.1f, 1.0f, 0.1f));
            LowPoly.Box("Post", t, Palette.White, new Vector3(0.9f, 0.9f, -0.35f), new Vector3(0.1f, 1.0f, 0.1f));
            // Striped awning, yellow and white like the Figma juice stand
            for (int i = 0; i < 6; i++)
            {
                float x = -1.0f + (i + 0.5f) * (2.1f / 6f) - 0.05f;
                var c = i % 2 == 0 ? Palette.Lemon : Palette.White;
                LowPoly.Part("Awning", t, LowPoly.Cube, c, new Vector3(x, 2.0f, -0.05f), new Vector3(2.1f / 6f, 0.08f, 1.3f), Quaternion.Euler(-14, 0, 0));
            }
            // Sign with a big lemon
            LowPoly.Box("Sign", t, Palette.White, new Vector3(0, 2.15f, 0.35f), new Vector3(1.1f, 0.5f, 0.06f));
            LowPoly.Part("Lemon", t, LowPoly.Dome, Palette.Lemon, new Vector3(0, 2.4f, 0.3f), new Vector3(0.35f, 0.3f, 0.25f));
            LowPoly.Part("Lemon", t, LowPoly.Dome, Palette.Lemon, new Vector3(0, 2.4f, 0.3f), new Vector3(0.35f, -0.3f, 0.25f));
            // Jug and lemons on the counter
            LowPoly.Part("Jug", t, LowPoly.Cylinder8, new Color(1f, 0.93f, 0.55f), new Vector3(-0.55f, 0.98f, 0), new Vector3(0.32f, 0.45f, 0.32f));
            for (int i = 0; i < 3; i++)
                LowPoly.Part("Lemon", t, LowPoly.Dome, Palette.Lemon, new Vector3(0.45f + i * 0.17f, 0.98f, 0.15f), new Vector3(0.16f, 0.14f, 0.13f));

            s._cupsStack = new GameObject("Cups").transform;
            s._cupsStack.SetParent(t, false);
            s._cupsStack.localPosition = new Vector3(0.1f, 0.98f, -0.2f);

            // Promotion posters (hidden until the player promotes)
            s._posters = new GameObject("Posters").transform;
            s._posters.SetParent(t, false);
            LowPoly.Box("Poster stand", s._posters, Palette.Wood, new Vector3(1.5f, 0, -0.7f), new Vector3(0.08f, 1.1f, 0.08f));
            LowPoly.Box("Poster", s._posters, Palette.Primary, new Vector3(1.5f, 0.9f, -0.7f), new Vector3(0.7f, 0.6f, 0.05f), 0);
            LowPoly.Box("Poster lemon", s._posters, Palette.Lemon, new Vector3(1.5f, 1.05f, -0.73f), new Vector3(0.25f, 0.25f, 0.02f));
            s._posters.gameObject.SetActive(false);

            s._soldOutSign = new GameObject("Sold out").transform;
            s._soldOutSign.SetParent(t, false);
            LowPoly.Box("Board", s._soldOutSign, Palette.Red, new Vector3(0, 1.2f, -0.5f), new Vector3(1.0f, 0.35f, 0.04f));
            s._soldOutSign.gameObject.SetActive(false);
            return s;
        }

        public void PlaceAt(StandPlot plot)
        {
            transform.position = plot.Position;
            transform.rotation = Quaternion.Euler(0, plot.Facing, 0);
        }

        /// <summary>Shows a little stack of cups (up to 10) for the juice that is left.</summary>
        public void SetCups(int cupsLeft)
        {
            int show = Mathf.Clamp(Mathf.CeilToInt(cupsLeft / 4f), 0, 10);
            while (_cupsStack.childCount > show) DestroyImmediate(_cupsStack.GetChild(_cupsStack.childCount - 1).gameObject);
            while (_cupsStack.childCount < show)
            {
                int i = _cupsStack.childCount;
                var x = (i % 5) * 0.15f;
                var y = (i / 5) * 0.2f;
                LowPoly.Part("Cup", _cupsStack, LowPoly.Cylinder8, i % 2 == 0 ? Palette.Lemon : new Color(1f, 0.85f, 0.35f), new Vector3(x, y, 0), new Vector3(0.12f, 0.2f, 0.12f));
            }
            _soldOutSign.gameObject.SetActive(cupsLeft <= 0);
        }

        public void SetPromoted(bool on) => _posters.gameObject.SetActive(on);

        public void ResetForPlanning()
        {
            SetPromoted(false);
            SetCups(0);
            _soldOutSign.gameObject.SetActive(false);
        }
    }
}
