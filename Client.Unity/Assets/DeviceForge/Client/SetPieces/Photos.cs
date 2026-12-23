using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// The test photo (docs/DEPTH.md 5.3): every phone with a camera takes the same picture at power-on, Pip and the people
    /// who built it. The camera's generation decides how good it is, so megapixels need no words: 48 big pale dots at first,
    /// sharp in the 2010s, a soft background with two lenses, a night picture, and a second, far shot with three lenses.
    /// </summary>
    public static class TestPhoto
    {
        // by camera generation, 1 to 10: how many dots across
        private static readonly int[] Across = { 48, 48, 96, 144, 240, 320, 480, 640, 640, 640, 640 };
        private const string Room = "scenes/scene_testphoto";
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly Color Plain = new Color(0.5f, 0.5f, 0.5f, 0.5f);   // Graphics.DrawTexture doubles its colour

        /// <summary>This phone has a camera on its board, so it has a photo.</summary>
        public static bool Has(Product p) { return p != null && p.Design != null && HasCamera(p.Design); }

        /// <summary>The design's camera number is filled in as soon as the company knows cameras; what counts is the part on the board.</summary>
        internal static bool HasCamera(Design d) { return d.CameraTier > 0 && Bench.Has(d, PartKind.Camera); }

        /// <summary>The photo in a white frame. Has(p) is true.</summary>
        public static VisualElement Of(Game g, Product p, float width)
        {
            int cam = Has(p) ? Mathf.Clamp(p.Design.CameraTier, 1, 10) : 1;
            var faces = new List<string>();
            if (g != null && p != null && p.Design != null)
                foreach (int id in p.Design.Signed)
                {
                    var who = g.PersonById(id);
                    string face = Smiling(who);
                    if (face != null && faces.Count < 4) faces.Add(face);
                }
            var frame = new VisualElement { name = "test-photo", pickingMode = PickingMode.Ignore };
            float edge = Mathf.Clamp(width * 0.035f, 2, 8), h = (width - 2 * edge) * 0.75f;
            frame.style.width = width; frame.style.height = h + 2 * edge;
            frame.style.flexShrink = 0;
            frame.style.backgroundColor = Theme.Text;
            Kit.Radius(frame, 4);
            frame.Add(Print(Take(cam, faces), edge, edge, width - 2 * edge, h));
            if (cam >= 9)
            {
                // three lenses: the same moment from far away, in the corner
                float w2 = (width - 2 * edge) * (cam >= 10 ? 0.42f : 0.34f);
                var far = new VisualElement { pickingMode = PickingMode.Ignore };
                far.style.position = Position.Absolute;
                far.style.right = edge; far.style.top = edge;
                far.style.width = w2 + 4; far.style.height = w2 * 0.75f + 4;
                far.style.backgroundColor = Theme.Text;
                far.Add(Print(Far(cam), 2, 2, w2, w2 * 0.75f));
                frame.Add(far);
            }
            return frame;
        }

        /// <summary>The person's laughing face when it is drawn, else the usual one. The founder turns round for a photo.</summary>
        internal static string Smiling(Person p)
        {
            if (p == null || string.IsNullOrEmpty(p.Face)) return null;
            string key = p.Face == "people/founder" ? "people/founder_desk_happy" : p.Face + "_happy";
            return Art.Has(key) ? key : Art.Has(p.Face) ? p.Face : null;
        }

        private static VisualElement Print(Texture2D t, float x, float y, float w, float h)
        {
            var e = StageKit.Put(new VisualElement { pickingMode = PickingMode.Ignore }, x, y);
            e.style.width = w; e.style.height = h;
            if (t != null) e.style.backgroundImage = new StyleBackground(t);
            else e.Add(Kit.Pic(Room, w, h, PictureFit.Cover));   // no graphics device: the room as it is
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            return e;
        }

        private static Texture2D Take(int cam, List<string> faces)
        {
            return Develop(cam + ":" + string.Join(",", faces), Across[cam], cam <= 1, (w, h) =>
            {
                bool night = cam == 8, soft = cam == 7 || cam >= 9;
                var room = Art.Tex(Room);
                var light = night ? new Color(0.10f, 0.12f, 0.24f, 0.5f) : Plain;
                if (soft && room != null)
                {
                    // two lenses: the background out of focus
                    var small = RenderTexture.GetTemporary(w / 12, h / 12, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    small.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(room, small);
                    Restore();
                    Draw(small, new Rect(0, 0, w, h), light);
                    RenderTexture.ReleaseTemporary(small);
                }
                else Draw(room, new Rect(0, 0, w, h), light);
                var skin = night ? new Color(0.40f, 0.40f, 0.50f, 0.5f) : Plain;
                // the makers stand in a row, Pip jumps in front
                float size = h * (faces.Count > 3 ? 0.50f : 0.56f);
                for (int i = 0; i < faces.Count; i++)
                {
                    float x = w * (0.5f + (i - (faces.Count - 1) / 2f) * (faces.Count > 3 ? 0.22f : 0.26f));
                    Draw(Art.Tex(faces[i]), new Rect(x - size / 2, h - size * 0.98f, size, size), skin);
                }
                float pip = h * 0.40f;
                Draw(Art.Tex("people/pip_cheer"), new Rect(w * 0.5f - pip / 2, h - pip, pip, pip), skin);
                // the first cameras wash everything out
                float pale = cam == 1 ? 0.34f : cam == 2 ? 0.2f : cam == 3 ? 0.1f : 0;
                if (pale > 0) Draw(Texture2D.whiteTexture, new Rect(0, 0, w, h), new Color(0.5f, 0.5f, 0.47f, pale / 2));
            });
        }

        private static Texture2D Far(int cam)
        {
            // the shelf with the little phones, which the wide shot shows as a few dots
            return Develop("far" + cam, 320, false, (w, h) => Graphics.DrawTexture(new Rect(0, 0, w, h), Art.Tex(Room), new Rect(0.17f, 0.64f, 0.31f, 0.31f), 0, 0, 0, 0, Plain));
        }

        private static RenderTexture _target;
        private static void Restore() { RenderTexture.active = _target; }

        private static void Draw(Texture t, Rect r, Color c)
        {
            if (t != null) Graphics.DrawTexture(r, t, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c);
        }

        /// <summary>Draws a picture once at its own number of dots and keeps it as a plain texture (a render texture is lost when a phone puts the app away).</summary>
        private static Texture2D Develop(string key, int w, bool dots, Action<int, int> draw)
        {
            Texture2D t;
            if (Cache.TryGetValue(key, out t) && t != null) return t;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Art.Tex(Room) == null) return null;
            if (Cache.Count > 24)
            {
                foreach (var old in Cache.Values) if (old != null) UnityEngine.Object.Destroy(old, 1);   // not under a photo on screen in this very frame
                Cache.Clear();
            }
            int h = w * 3 / 4;
            var before = RenderTexture.active;
            _target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture.active = _target;
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0, w, h, 0);
                GL.Clear(true, true, Color.black);
                draw(w, h);
                Restore();
                t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "TestPhoto", wrapMode = TextureWrapMode.Clamp, filterMode = dots ? FilterMode.Point : FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply(false, true);
            }
            catch (Exception e) { Debug.LogException(e); t = null; }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(_target);
                _target = null;
            }
            Cache[key] = t;
            return t;
        }
    }

    /// <summary>The team photo of the year report: the faces of that year in the room of that year.</summary>
    public static class TeamPhoto
    {
        /// <param name="people">Person ids, the founder first (YearReport.Team).</param>
        /// <param name="facility">1 garage to 5 campus (YearReport.Facility).</param>
        public static VisualElement Of(Game g, List<int> people, int facility, float width)
        {
            float edge = Mathf.Clamp(width * 0.018f, 3, 10), w = width - 2 * edge, h = w * 0.45f;
            var frame = new VisualElement { name = "team-photo", pickingMode = PickingMode.Ignore };
            frame.style.width = width; frame.style.height = h + 2 * edge;
            frame.style.flexShrink = 0;
            frame.style.backgroundColor = Theme.Text;
            Kit.Radius(frame, 6);
            var inner = StageKit.Put(new VisualElement { pickingMode = PickingMode.Ignore }, edge, edge);
            inner.style.width = w; inner.style.height = h;
            inner.style.overflow = Overflow.Hidden;
            var room = Kit.Pic(ArtKeys.Room(Mathf.Clamp(facility, 1, 5)), w, h, PictureFit.Cover);
            StageKit.Put(room, 0, 0);
            inner.Add(room);
            var faces = new List<string>();
            if (g != null && people != null)
                foreach (int id in people) { string f = TestPhoto.Smiling(g.PersonById(id)); if (f != null) faces.Add(f); }
            // up to six in one row; more stand in two, the later ones behind
            int back = faces.Count > 6 ? faces.Count / 2 : 0, front = faces.Count - back;
            float size = Mathf.Min(h * (back > 0 ? 0.62f : 0.74f), w / Mathf.Max(3.2f, Mathf.Max(front, back) * 0.86f));
            Action<int, int, float> row = (from, n, bottom) =>
            {
                float step = Mathf.Min(size * 0.92f, (w - size) / Mathf.Max(1, n - 1));
                for (int i = 0; i < n; i++)
                {
                    var f = Kit.Pic(faces[from + i], size);
                    f.style.position = Position.Absolute;
                    f.style.left = w / 2 + (i - (n - 1) / 2f) * step - size / 2;
                    f.style.bottom = bottom;
                    inner.Add(f);
                }
            };
            if (back > 0) row(front, back, h * 0.26f);
            row(0, front, -size * 0.04f);
            var pip = Kit.Pic("people/pip_cheer", size * 0.6f);
            pip.style.position = Position.Absolute;
            pip.style.right = w * 0.02f; pip.style.bottom = 0;
            inner.Add(pip);
            frame.Add(inner);
            return frame;
        }
    }
}
