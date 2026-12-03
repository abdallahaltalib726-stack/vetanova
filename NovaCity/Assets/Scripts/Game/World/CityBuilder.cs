using System.Collections.Generic;
using UnityEngine;
using Vetanova.Economy;

namespace Vetanova.Game.World
{
    /// <summary>A place the juice stand can be set up, with the sidewalk customers use.</summary>
    public sealed class StandPlot
    {
        public string LocationId;
        public Vector3 Position;      // where the stand stands
        public float Facing;          // y rotation so the counter faces the sidewalk
        public Vector3 WalkFrom;      // passers-by come from here...
        public Vector3 WalkTo;        // ...and leave towards here
        public Vector3 Counter;       // where customers stop to buy
    }

    /// <summary>A labelled spot on the map (the Figma "pins").</summary>
    public sealed class MapPin
    {
        public string Id;
        public string LabelKey;
        public Vector3 Anchor;
        public bool Playable;
        public bool Locked;
    }

    /// <summary>
    /// Builds the "Nova City · Starter District" diorama from the Figma 3D concept:
    /// a square block of land, two crossing roads, homes, a school, a park with a
    /// fountain, the four starter shop plots, a domed Islamic bank and locked
    /// downtown towers. Everything is made from flat-coloured low-poly parts.
    /// </summary>
    public sealed class CityBuilder
    {
        public const float Half = 14f;          // the district is 28 x 28 units
        public const float RoadHalfWidth = 1.5f;
        public const float SidewalkWidth = 1.1f;

        public readonly List<StandPlot> Plots = new List<StandPlot>();
        public readonly List<MapPin> Pins = new List<MapPin>();
        public readonly List<Vector3[]> CarLanes = new List<Vector3[]>();
        public Transform Root { get; private set; }

        public Transform Build(Transform parent)
        {
            Root = new GameObject("Nova City").transform;
            Root.SetParent(parent, false);

            Ground();
            Roads();
            Homes(new Vector3(-8.5f, 0, 8.5f));
            School(new Vector3(-8.5f, 0, -8.5f));
            Park(new Vector3(8.5f, 0, -8.5f));
            Shops();
            Bank(new Vector3(4.6f, 0, 4.6f));
            Downtown(new Vector3(10.2f, 0, 10.2f));
            Palms();
            StandPlots();
            return Root;
        }

        // ---------- Land and roads ----------

        private void Ground()
        {
            var t = Root;
            LowPoly.Box("Dirt", t, Palette.Dirt, new Vector3(0, -2.2f, 0), new Vector3(Half * 2, 2f, Half * 2));
            LowPoly.Box("Grass", t, Palette.Grass, new Vector3(0, -0.2f, 0), new Vector3(Half * 2, 0.2f, Half * 2));
        }

        private void Roads()
        {
            float len = Half * 2;
            float walk = RoadHalfWidth + SidewalkWidth;
            // Sand sidewalks under the roads
            LowPoly.Box("Sidewalk EW", Root, Palette.Sand, new Vector3(0, -0.02f, 0), new Vector3(len, 0.04f, walk * 2));
            LowPoly.Box("Sidewalk NS", Root, Palette.Sand, new Vector3(0, -0.02f, 0), new Vector3(walk * 2, 0.04f, len));
            LowPoly.Box("Road EW", Root, Palette.Road, new Vector3(0, 0.0f, 0), new Vector3(len, 0.05f, RoadHalfWidth * 2));
            LowPoly.Box("Road NS", Root, Palette.Road, new Vector3(0, 0.0f, 0), new Vector3(RoadHalfWidth * 2, 0.05f, len));

            // Dashed centre lines
            for (float x = -Half + 1; x < Half; x += 2.2f)
            {
                if (Mathf.Abs(x) < RoadHalfWidth + 0.5f) continue;
                LowPoly.Box("Dash", Root, Palette.White, new Vector3(x, 0.05f, 0), new Vector3(1f, 0.01f, 0.12f));
                LowPoly.Box("Dash", Root, Palette.White, new Vector3(0, 0.05f, x), new Vector3(0.12f, 0.01f, 1f));
            }

            // Lanes for little cars
            float lane = RoadHalfWidth * 0.5f;
            CarLanes.Add(new[] { new Vector3(-Half, 0.05f, -lane), new Vector3(Half, 0.05f, -lane) });
            CarLanes.Add(new[] { new Vector3(Half, 0.05f, lane), new Vector3(-Half, 0.05f, lane) });
            CarLanes.Add(new[] { new Vector3(lane, 0.05f, -Half), new Vector3(lane, 0.05f, Half) });
            CarLanes.Add(new[] { new Vector3(-lane, 0.05f, Half), new Vector3(-lane, 0.05f, -Half) });
        }

        // ---------- Buildings ----------

        private static Transform Group(string name, Transform parent, Vector3 position)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = position;
            return g;
        }

        private static void House(Transform parent, Vector3 pos, Color wall, Color roof, float w, float d, float h, float yRot)
        {
            var g = Group("House", parent, pos);
            g.localRotation = Quaternion.Euler(0, yRot, 0);
            LowPoly.Box("Walls", g, wall, Vector3.zero, new Vector3(w, h, d));
            LowPoly.Part("Roof", g, LowPoly.Gable, roof, new Vector3(0, h, 0), new Vector3(w + 0.3f, h * 0.55f, d + 0.3f));
            LowPoly.Box("Door", g, Palette.Wood, new Vector3(0, 0, -d / 2f - 0.01f), new Vector3(0.45f, 0.75f, 0.05f));
            LowPoly.Box("Window", g, Palette.Sky, new Vector3(-w * 0.28f, h * 0.45f, -d / 2f - 0.01f), new Vector3(0.4f, 0.35f, 0.05f));
            LowPoly.Box("Window", g, Palette.Sky, new Vector3(w * 0.28f, h * 0.45f, -d / 2f - 0.01f), new Vector3(0.4f, 0.35f, 0.05f));
        }

        private void Homes(Vector3 centre)
        {
            var g = Group("Homes", Root, centre);
            House(g, new Vector3(-2.6f, 0, 2.4f), Palette.Sand, Palette.Roof, 2.4f, 2.2f, 1.6f, 0);
            House(g, new Vector3(1.6f, 0, 2.6f), Palette.Pink, Palette.Roof, 2.2f, 2.2f, 1.5f, 0);
            House(g, new Vector3(-2.4f, 0, -1.6f), Palette.Sky, Palette.Roof, 2.2f, 2.0f, 1.5f, 90);
            House(g, new Vector3(1.8f, 0, -1.8f), Palette.Lime, Palette.Roof, 2.3f, 2.2f, 1.6f, 0);
            Tree(g, new Vector3(-0.3f, 0, 0.4f), 1.1f);
            Tree(g, new Vector3(4.0f, 0, 0.2f), 0.9f);
            Pins.Add(new MapPin { Id = "homes", LabelKey = "pin.homes", Anchor = centre + new Vector3(0, 3.4f, 0) });
        }

        private void School(Vector3 centre)
        {
            var g = Group("School", Root, centre);
            LowPoly.Box("Main", g, Palette.Roof, new Vector3(0, 0, 0.5f), new Vector3(5f, 2.4f, 3f));
            LowPoly.Part("Roof", g, LowPoly.Gable, Palette.Roof * 0.85f + new Color(0, 0, 0, 0.15f), new Vector3(0, 2.4f, 0.5f), new Vector3(5.3f, 1f, 3.3f));
            LowPoly.Box("Entrance", g, Palette.White, new Vector3(0, 0, -1.05f), new Vector3(1.4f, 1.3f, 0.2f));
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                LowPoly.Box("Window", g, Palette.Sky, new Vector3(i * 0.95f, 1.2f, -1.01f), new Vector3(0.55f, 0.6f, 0.05f));
            }
            // Flag
            LowPoly.Part("Pole", g, LowPoly.Cylinder8, Palette.White, new Vector3(3f, 0, -1.6f), new Vector3(0.08f, 3.2f, 0.08f));
            LowPoly.Box("Flag", g, Palette.Green, new Vector3(3.35f, 2.6f, -1.6f), new Vector3(0.7f, 0.45f, 0.04f));
            // Playground
            LowPoly.Box("Yard", g, Palette.Sand, new Vector3(-0.5f, 0, -2.8f), new Vector3(4.5f, 0.03f, 2.2f));
            Tree(g, new Vector3(-3.8f, 0, -2.6f), 1f);
            Pins.Add(new MapPin { Id = "school", LabelKey = "pin.school", Anchor = centre + new Vector3(0, 4.2f, 0.5f) });
        }

        private void Park(Vector3 centre)
        {
            var g = Group("Park", Root, centre);
            LowPoly.Box("Lawn", g, Palette.Lime, new Vector3(0, 0, 0), new Vector3(9.5f, 0.04f, 9.5f));
            LowPoly.Part("Pond", g, LowPoly.Cylinder8, Palette.Sand, new Vector3(0, 0, 0), new Vector3(4.2f, 0.25f, 4.2f));
            LowPoly.Part("Water", g, LowPoly.Cylinder8, Palette.Water, new Vector3(0, 0.02f, 0), new Vector3(3.6f, 0.25f, 3.6f));
            LowPoly.Part("Fountain", g, LowPoly.Cylinder8, Palette.White, new Vector3(0, 0, 0), new Vector3(0.6f, 0.9f, 0.6f));
            LowPoly.Part("Spray", g, LowPoly.TreeCone, Palette.Sky, new Vector3(0, 0.9f, 0), new Vector3(0.5f, 0.6f, 0.5f));
            Tree(g, new Vector3(-3.4f, 0, 3.2f), 1.3f);
            Tree(g, new Vector3(3.3f, 0, 3.4f), 1.1f);
            Tree(g, new Vector3(3.6f, 0, -3.0f), 1.4f);
            Tree(g, new Vector3(-3.2f, 0, -3.5f), 1.0f);
            Tree(g, new Vector3(0.4f, 0, -3.9f), 0.9f);
            // Benches
            LowPoly.Box("Bench", g, Palette.Wood, new Vector3(-2.6f, 0, 0), new Vector3(0.4f, 0.3f, 1.2f));
            LowPoly.Box("Bench", g, Palette.Wood, new Vector3(2.6f, 0, 0), new Vector3(0.4f, 0.3f, 1.2f));
            Pins.Add(new MapPin { Id = "park", LabelKey = "pin.park", Anchor = centre + new Vector3(0, 2.6f, 0) });
        }

        private void Shop(string id, string labelKey, Vector3 pos, Color body, Color awning, float w, float d, float h)
        {
            var g = Group(id, Root, pos);
            LowPoly.Box("Body", g, body, Vector3.zero, new Vector3(w, h, d));
            LowPoly.Part("Roof", g, LowPoly.Pyramid, Color.Lerp(body, Palette.Roof, 0.55f), new Vector3(0, h, 0), new Vector3(w + 0.2f, 1.2f, d + 0.2f));
            LowPoly.Box("Window", g, Palette.Sky, new Vector3(0, 0.6f, -d / 2f - 0.01f), new Vector3(w * 0.6f, 0.8f, 0.05f));
            // Striped awning in the shop's brand colour
            int stripes = 6;
            for (int i = 0; i < stripes; i++)
            {
                float x = -w / 2f + (i + 0.5f) * (w / stripes);
                var c = i % 2 == 0 ? awning : Palette.White;
                LowPoly.Part("Awning", g, LowPoly.Cube, c, new Vector3(x, h * 0.78f, -d / 2f - 0.35f), new Vector3(w / stripes, 0.08f, 0.8f), Quaternion.Euler(-20, 0, 0));
            }
            Pins.Add(new MapPin { Id = id, LabelKey = labelKey, Anchor = pos + new Vector3(0, h + 2.0f, 0) });
        }

        private void Shops()
        {
            // North-east block: the starter shops along the roads.
            Shop("bakery", "pin.bakery", new Vector3(8.2f, 0, 4.2f), Palette.Pink, Palette.Roof, 2.6f, 2.4f, 2.2f);
            Shop("toys", "pin.toys", new Vector3(4.2f, 0, 9.0f), Palette.Sky, Palette.Primary, 2.6f, 2.4f, 2.0f);
            // Car wash: an open bay
            var cw = Group("carwash", Root, new Vector3(-4.6f, 0, -4.8f));
            LowPoly.Box("Base", cw, Palette.Sand, Vector3.zero, new Vector3(3.2f, 0.05f, 2.6f));
            LowPoly.Box("Pillar", cw, Palette.Lime, new Vector3(-1.4f, 0, 0), new Vector3(0.3f, 1.8f, 2.4f));
            LowPoly.Box("Pillar", cw, Palette.Lime, new Vector3(1.4f, 0, 0), new Vector3(0.3f, 1.8f, 2.4f));
            LowPoly.Box("Roof", cw, Palette.Lime, new Vector3(0, 1.8f, 0), new Vector3(3.3f, 0.35f, 2.6f));
            LowPoly.Box("Brush", cw, Palette.Sky, new Vector3(0, 0.05f, 0), new Vector3(0.3f, 1.5f, 0.3f));
            Pins.Add(new MapPin { Id = "carwash", LabelKey = "pin.carwash", Anchor = new Vector3(-4.6f, 3.6f, -4.8f) });
        }

        private void Bank(Vector3 pos)
        {
            var g = Group("Islamic bank", Root, pos);
            LowPoly.Box("Steps", g, Palette.Sand, Vector3.zero, new Vector3(3.4f, 0.25f, 3.4f));
            LowPoly.Box("Hall", g, Palette.White, new Vector3(0, 0.25f, 0), new Vector3(2.8f, 1.8f, 2.8f));
            LowPoly.Part("Drum", g, LowPoly.Cylinder8, Palette.White, new Vector3(0, 2.05f, 0), new Vector3(1.8f, 0.4f, 1.8f));
            LowPoly.Part("Dome", g, LowPoly.Dome, Palette.Gold, new Vector3(0, 2.45f, 0), new Vector3(1.9f, 2.2f, 1.9f));
            LowPoly.Part("Finial", g, LowPoly.Cylinder8, Palette.Gold, new Vector3(0, 3.5f, 0), new Vector3(0.08f, 0.5f, 0.08f));
            for (int i = -1; i <= 1; i++)
            {
                LowPoly.Part("Column", g, LowPoly.Cylinder8, Palette.Sand, new Vector3(i * 0.8f, 0.25f, -1.55f), new Vector3(0.22f, 1.8f, 0.22f));
                LowPoly.Part("Column", g, LowPoly.Cylinder8, Palette.Sand, new Vector3(-1.55f, 0.25f, i * 0.8f), new Vector3(0.22f, 1.8f, 0.22f));
            }
            LowPoly.Box("Door", g, Palette.Wood, new Vector3(0, 0.25f, -1.41f), new Vector3(0.6f, 1f, 0.05f));
            Pins.Add(new MapPin { Id = "bank", LabelKey = "pin.bank", Anchor = pos + new Vector3(0, 4.4f, 0) });
        }

        private void Downtown(Vector3 pos)
        {
            var g = Group("Downtown", Root, pos);
            LowPoly.Box("Tower", g, Palette.Tower, new Vector3(-1.2f, 0, 0.6f), new Vector3(2.2f, 7.5f, 2.2f));
            LowPoly.Box("Tower", g, Palette.TowerLight, new Vector3(1.4f, 0, -1.2f), new Vector3(2.0f, 5.2f, 2.0f));
            LowPoly.Box("Tower", g, Palette.Tower * 0.9f + new Color(0, 0, 0, 0.1f), new Vector3(1.6f, 0, 1.8f), new Vector3(1.6f, 4f, 1.6f));
            // Window bands
            for (float y = 1f; y < 7f; y += 1.2f)
                LowPoly.Box("Band", g, Palette.Sky, new Vector3(-1.2f, y, -0.52f), new Vector3(2.0f, 0.3f, 0.05f));
            Pins.Add(new MapPin { Id = "downtown", LabelKey = "pin.downtown", Anchor = pos + new Vector3(0, 8.6f, 0), Locked = true });
        }

        private void Palms()
        {
            float edge = RoadHalfWidth + SidewalkWidth + 0.6f;
            var spots = new[]
            {
                new Vector3(-6f, 0, edge), new Vector3(-11f, 0, edge), new Vector3(edge, 0, -11.5f),
                new Vector3(-edge, 0, 12f), new Vector3(11.5f, 0, -edge), new Vector3(-12f, 0, -edge),
            };
            foreach (var s in spots) Palm(Root, s);
        }

        // ---------- Nature ----------

        public static void Tree(Transform parent, Vector3 pos, float size)
        {
            var g = Group("Tree", parent, pos);
            LowPoly.Part("Trunk", g, LowPoly.Cylinder8, Palette.Wood, Vector3.zero, new Vector3(0.22f, 0.6f, 0.22f) * size);
            LowPoly.Part("Leaves", g, LowPoly.TreeCone, Palette.Leaf, new Vector3(0, 0.5f * size, 0), new Vector3(1.3f, 1.4f, 1.3f) * size);
            LowPoly.Part("Leaves", g, LowPoly.TreeCone, Palette.LeafDark, new Vector3(0, 1.2f * size, 0), new Vector3(1.0f, 1.1f, 1.0f) * size);
        }

        public static void Palm(Transform parent, Vector3 pos)
        {
            var g = Group("Palm", parent, pos);
            for (int i = 0; i < 4; i++)
                LowPoly.Part("Trunk", g, LowPoly.Cylinder8, Palette.Wood, new Vector3(i * 0.05f, i * 0.55f, 0), new Vector3(0.22f - i * 0.02f, 0.55f, 0.22f - i * 0.02f));
            var top = new Vector3(0.2f, 2.2f, 0);
            for (int i = 0; i < 6; i++)
            {
                var rot = Quaternion.Euler(0, i * 60f, 0) * Quaternion.Euler(0, 0, -25f);
                var leaf = LowPoly.Part("Frond", g, LowPoly.Cube, i % 2 == 0 ? Palette.Leaf : Palette.LeafDark, top, new Vector3(1.4f, 0.06f, 0.35f), rot);
                leaf.transform.localPosition = top + rot * new Vector3(0.6f, 0, 0);
            }
        }

        // ---------- Juice stand plots ----------

        private void StandPlots()
        {
            float sidewalk = RoadHalfWidth + SidewalkWidth * 0.5f;    // centre line of the sidewalk
            // Near the park: south side of the east-west road, facing north.
            Plots.Add(new StandPlot
            {
                LocationId = LocationIds.Park,
                Position = new Vector3(5.2f, 0, -(RoadHalfWidth + SidewalkWidth + 0.9f)),
                Facing = 180f,
                WalkFrom = new Vector3(-Half + 0.5f, 0, -sidewalk),
                WalkTo = new Vector3(Half - 0.5f, 0, -sidewalk),
                Counter = new Vector3(5.2f, 0, -sidewalk - 0.15f),
            });
            // School street: west side of the north-south road, next to the school, facing east.
            Plots.Add(new StandPlot
            {
                LocationId = LocationIds.SchoolStreet,
                Position = new Vector3(-(RoadHalfWidth + SidewalkWidth + 0.9f), 0, -9.6f),
                Facing = -90f,
                WalkFrom = new Vector3(-sidewalk, 0, Half - 0.5f),
                WalkTo = new Vector3(-sidewalk, 0, -Half + 0.5f),
                Counter = new Vector3(-sidewalk - 0.15f, 0, -9.6f),
            });
            // The juice stand pin follows whichever plot is used (set by the stand view).
            Pins.Add(new MapPin { Id = "juice", LabelKey = "pin.juice", Anchor = Plots[0].Position + new Vector3(0, 3.2f, 0), Playable = true });
        }

        public StandPlot PlotFor(string locationId)
        {
            foreach (var p in Plots) if (p.LocationId == locationId) return p;
            return Plots[0];
        }
    }
}
