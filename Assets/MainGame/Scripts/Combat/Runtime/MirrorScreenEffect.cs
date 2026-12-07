using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GARA.Combat
{
    // Mirror Practice's glass: a standing pane (GARA/Mirror Pane) that rises
    // out of the floor, with a back layer and a front layer drawn either side
    // of FigureOrder, so a figure sorted there reads as standing inside the
    // glass. Ripple() sends rings across it; Close() sinks it back and
    // destroys it; Shatter() breaks it into shards (radiating from a point)
    // that burst outward, tumble down and fade, then destroys it.
    // OpenFigure() makes glass in a figure's shape instead: a snapshot of
    // the figure as drawn, in the glass's look, that shatters the same way.
    public class MirrorScreenEffect : MonoBehaviour
    {
        private static readonly int FigureTexId = Shader.PropertyToID("_FigureTex");
        private static readonly int MaskedId = Shader.PropertyToID("_Masked");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        private const int MaxSnapshotPixels = 2048;
        private static readonly int RippleId = Shader.PropertyToID("_Ripple");
        private static readonly int RippleTimeId = Shader.PropertyToID("_RippleTime");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int PartId = Shader.PropertyToID("_Part");

        private const float RippleDuration = 0.9f;

        // Shatter tuning.
        private const int ShatterRays = 9;
        private const float ShatterDuration = 1.1f;
        private const float ShatterFadeStart = 0.45f;
        private const float ShatterGravity = 14f;
        private static readonly float[] ShatterRings = { 0.16f, 0.42f, 0.75f, 2.5f };
        private static readonly Color EdgeLit = new(1f, 1f, 1f, 0.9f);
        private static readonly Color EdgeShade = new(0.35f, 0.55f, 0.6f, 0.75f);

        private float _openDuration = 0.4f;
        private float _closeDuration = 0.3f;

        private SpriteRenderer _back;
        private SpriteRenderer _front;
        private Material _backMaterial;
        private Material _frontMaterial;
        private Material _edgeMaterial;
        private Texture2D _texture;
        private Sprite _sprite;
        private RenderTexture _figure;
        private Vector2 _size;
        private int _sortingLayerId;
        private float _elapsed;
        private float _rippleElapsed = float.PositiveInfinity;
        private float _closeElapsed = -1f;
        private float _shatterElapsed = -1f;
        private readonly List<Shard> _shards = new();

        private sealed class Shard
        {
            public Transform transform;
            public Mesh mesh;
            public Vector3 velocity;
            public float spin;
        }

        // Order the figure inside the glass should sort at.
        public int FigureOrder { get; private set; }

        // Seconds from Open until the glass stands at full height.
        public float OpenDuration => _openDuration;

        // Centre of the glass, in world space.
        public Vector3 Centre => transform.position + new Vector3(0f, _size.y * 0.5f, 0f);

        // foot: where the glass's base stands. size: its world width and
        // height. figureOrder: the order sandwiched between its layers.
        public static MirrorScreenEffect Open(Shader shader, Transform parent, Vector3 foot, Vector2 size, int sortingLayerId, int figureOrder, float openDuration = 0.4f, float closeDuration = 0.3f)
        {
            var root = new GameObject("Mirror Screen");
            root.transform.SetParent(parent, false);
            root.transform.position = foot;
            var mirror = root.AddComponent<MirrorScreenEffect>();
            mirror._openDuration = openDuration;
            mirror._closeDuration = closeDuration;
            mirror.Build(shader, size, sortingLayerId, figureOrder);
            mirror.Ripple();
            return mirror;
        }

        // Glass in figure's shape, standing exactly over it: figure as drawn
        // right now (padding world units of room around it), in the glass's
        // look, rippling. Hide the figure itself once this is up. Sorts its
        // body just below figureOrder and its reflections just above.
        public static MirrorScreenEffect OpenFigure(Shader shader, Transform parent, Renderer figure, float padding, int figureOrder)
        {
            var bounds = figure.bounds;
            var size = new Vector2(bounds.size.x + padding * 2f, bounds.size.y + padding * 2f);
            var foot = new Vector3(bounds.center.x, bounds.min.y - padding, figure.transform.position.z);
            var snapshot = Snapshot(figure, foot, size);

            var root = new GameObject("Mirror Figure Glass");
            root.transform.SetParent(parent, false);
            root.transform.position = foot;
            var mirror = root.AddComponent<MirrorScreenEffect>();
            mirror._openDuration = 0f;
            mirror._figure = snapshot;
            mirror.Build(shader, size, figure.sortingLayerID, figureOrder);
            foreach (var material in new[] { mirror._backMaterial, mirror._frontMaterial, mirror._edgeMaterial })
            {
                material.SetTexture(FigureTexId, snapshot);
                material.SetFloat(MaskedId, 1f);
            }

            mirror.Ripple();
            // Showing from this frame on, as the figure it stands in for goes.
            mirror.Apply(1f, 1f);
            return mirror;
        }

        // Draws figure, as it is drawn now, into a texture covering the
        // world rectangle size wide and tall standing on foot, at about the
        // main camera's pixels per unit.
        private static RenderTexture Snapshot(Renderer figure, Vector3 foot, Vector2 size)
        {
            var camera = Camera.main;
            var pixelsPerUnit = camera != null && camera.orthographic && camera.orthographicSize > 0f
                ? camera.pixelHeight / (camera.orthographicSize * 2f)
                : 100f;
            var width = Mathf.Clamp(Mathf.CeilToInt(size.x * pixelsPerUnit), 1, MaxSnapshotPixels);
            var height = Mathf.Clamp(Mathf.CeilToInt(size.y * pixelsPerUnit), 1, MaxSnapshotPixels);
            var snapshot = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "Mirror Figure Snapshot" };

            // An orthographic eye in front of the rectangle's centre, looking
            // into the stage (+z), framing exactly the rectangle.
            var centre = foot + new Vector3(0f, size.y * 0.5f, 0f);
            var view = Matrix4x4.TRS(centre - Vector3.forward * 50f, Quaternion.identity, new Vector3(1f, 1f, -1f)).inverse;
            var projection = Matrix4x4.Ortho(-size.x * 0.5f, size.x * 0.5f, -size.y * 0.5f, size.y * 0.5f, 0.01f, 100f);

            var commands = new CommandBuffer { name = "Mirror Figure Snapshot" };
            try
            {
                commands.SetRenderTarget(snapshot);
                commands.ClearRenderTarget(false, true, Color.clear);
                commands.SetViewProjectionMatrices(view, projection);
                var materials = figure.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null)
                    {
                        commands.DrawRenderer(figure, materials[i], i, 0);
                    }
                }

                Graphics.ExecuteCommandBuffer(commands);
            }
            finally
            {
                commands.Release();
            }

            return snapshot;
        }

        public void Ripple()
        {
            _rippleElapsed = 0f;
        }

        public void Close()
        {
            if (_closeElapsed < 0f && _shatterElapsed < 0f)
            {
                _closeElapsed = 0f;
            }
        }

        // Breaks the glass at impact (world space; clamped onto the pane).
        public void Shatter(Vector3 impact)
        {
            if (_shatterElapsed >= 0f)
            {
                return;
            }

            _shatterElapsed = 0f;
            _closeElapsed = -1f;
            transform.localScale = Vector3.one;
            _back.enabled = false;
            _front.enabled = false;

            var local = transform.InverseTransformPoint(impact);
            var halfWidth = _size.x * 0.5f;
            var centre = new Vector2(Mathf.Clamp(local.x, -halfWidth * 0.8f, halfWidth * 0.8f), Mathf.Clamp(local.y, _size.y * 0.1f, _size.y * 0.9f));
            var reach = Mathf.Max(_size.x, _size.y);
            var edgeWidth = Mathf.Min(_size.x, _size.y) * 0.012f;

            // Rays out from the impact, jittered, crossed by jittered rings:
            // each cell between two rays and two rings is a shard.
            var angles = new float[ShatterRays];
            var start = Random.value * Mathf.PI * 2f;
            for (var i = 0; i < ShatterRays; i++)
            {
                angles[i] = start + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / ShatterRays;
            }

            var points = new Vector2[ShatterRings.Length, ShatterRays];
            for (var ring = 0; ring < ShatterRings.Length; ring++)
            {
                for (var ray = 0; ray < ShatterRays; ray++)
                {
                    var radius = ShatterRings[ring] * reach * Random.Range(0.8f, 1.2f);
                    points[ring, ray] = centre + new Vector2(Mathf.Cos(angles[ray]), Mathf.Sin(angles[ray])) * radius;
                }
            }

            for (var ring = 0; ring < ShatterRings.Length; ring++)
            {
                for (var ray = 0; ray < ShatterRays; ray++)
                {
                    var next = (ray + 1) % ShatterRays;
                    var polygon = ring == 0
                        ? new List<Vector2> { centre, points[0, ray], points[0, next] }
                        : new List<Vector2> { points[ring - 1, ray], points[ring, ray], points[ring, next], points[ring - 1, next] };
                    polygon = ClipToPane(polygon, halfWidth, _size.y);
                    if (polygon.Count >= 3)
                    {
                        SpawnShard(polygon, centre, ring, edgeWidth);
                    }
                }
            }
        }

        private void SpawnShard(List<Vector2> polygon, Vector2 impact, int ring, float edgeWidth)
        {
            var middle = Vector2.zero;
            foreach (var point in polygon)
            {
                middle += point;
            }

            middle /= polygon.Count;

            // Fill: a fan around the middle, UVs where it sat on the pane so
            // the glass's own look carries over. Edges: a thin strip just
            // inside each side, lit on sides facing up-left, UVs too so a
            // figure-shaped glass cuts them to its outline.
            var vertices = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { PaneUv(middle) };
            var colors = new List<Color> { Color.white };
            foreach (var point in polygon)
            {
                vertices.Add(point - middle);
                uvs.Add(PaneUv(point));
                colors.Add(Color.white);
            }

            var fill = new List<int>();
            for (var i = 0; i < polygon.Count; i++)
            {
                fill.Add(0);
                fill.Add(1 + (i + 1) % polygon.Count);
                fill.Add(1 + i);
            }

            var edges = new List<int>();
            var light = new Vector2(-0.6f, 0.8f);
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i] - middle;
                var b = polygon[(i + 1) % polygon.Count] - middle;
                var inward = -Vector2.Perpendicular(b - a).normalized;
                if (Vector2.Dot(inward, -a) < 0f)
                {
                    inward = -inward;
                }

                var color = Vector2.Dot(-inward, light) > 0f ? EdgeLit : EdgeShade;
                var first = vertices.Count;
                foreach (var corner in new[] { a, b, b + inward * edgeWidth, a + inward * edgeWidth })
                {
                    vertices.Add(corner);
                    uvs.Add(PaneUv(middle + corner));
                    colors.Add(color);
                }

                edges.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            var mesh = new Mesh { name = "Glass Shard" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = 3;
            // Back and front layers draw the same fill; the edges go on top.
            mesh.SetTriangles(fill, 0);
            mesh.SetTriangles(fill, 1);
            mesh.SetTriangles(edges, 2);

            var shardObject = new GameObject("Shard");
            shardObject.transform.SetParent(transform, false);
            shardObject.transform.localPosition = middle;
            shardObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = shardObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = new[] { _backMaterial, _frontMaterial, _edgeMaterial };
            meshRenderer.sortingLayerID = _sortingLayerId;
            meshRenderer.sortingOrder = FigureOrder + 1;

            // Pieces near the impact fly hardest.
            var away = middle - impact;
            var direction = away.sqrMagnitude > 1e-4f ? away.normalized : Random.insideUnitCircle.normalized;
            var burst = Mathf.Lerp(5f, 1.5f, ring / (float)(ShatterRings.Length - 1)) * Random.Range(0.7f, 1.3f);
            _shards.Add(new Shard
            {
                transform = shardObject.transform,
                mesh = mesh,
                velocity = direction * burst + Vector2.up * Random.Range(0.5f, 2.5f),
                spin = Random.Range(-360f, 360f)
            });
        }

        // UV on the pane quad (0-1 across, 0-1 up) of a pane-local point.
        private Vector2 PaneUv(Vector2 point)
        {
            return new Vector2(point.x / _size.x + 0.5f, point.y / _size.y);
        }

        // Clips polygon to the pane: x within +-halfWidth, y within 0-height.
        private static List<Vector2> ClipToPane(List<Vector2> polygon, float halfWidth, float height)
        {
            polygon = ClipEdge(polygon, p => p.x >= -halfWidth, (a, b) => Cross(a, b, (-halfWidth - a.x) / (b.x - a.x)));
            polygon = ClipEdge(polygon, p => p.x <= halfWidth, (a, b) => Cross(a, b, (halfWidth - a.x) / (b.x - a.x)));
            polygon = ClipEdge(polygon, p => p.y >= 0f, (a, b) => Cross(a, b, (0f - a.y) / (b.y - a.y)));
            polygon = ClipEdge(polygon, p => p.y <= height, (a, b) => Cross(a, b, (height - a.y) / (b.y - a.y)));
            return polygon;
        }

        private static Vector2 Cross(Vector2 a, Vector2 b, float t)
        {
            return Vector2.Lerp(a, b, t);
        }

        // One Sutherland-Hodgman pass against a single side.
        private static List<Vector2> ClipEdge(List<Vector2> polygon, System.Func<Vector2, bool> inside, System.Func<Vector2, Vector2, Vector2> crossing)
        {
            var result = new List<Vector2>();
            for (var i = 0; i < polygon.Count; i++)
            {
                var current = polygon[i];
                var previous = polygon[(i + polygon.Count - 1) % polygon.Count];
                var currentIn = inside(current);
                var previousIn = inside(previous);
                if (currentIn)
                {
                    if (!previousIn)
                    {
                        result.Add(crossing(previous, current));
                    }

                    result.Add(current);
                }
                else if (previousIn)
                {
                    result.Add(crossing(previous, current));
                }
            }

            return result;
        }

        private void Build(Shader shader, Vector2 size, int sortingLayerId, int figureOrder)
        {
            _size = size;
            _sortingLayerId = sortingLayerId;
            FigureOrder = figureOrder;

            _texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var white = new Color32[16];
            for (var i = 0; i < white.Length; i++)
            {
                white[i] = new Color32(255, 255, 255, 255);
            }

            _texture.SetPixels32(white);
            _texture.Apply();
            // One unit square, pivot at the bottom centre.
            _sprite = Sprite.Create(_texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0f), 4f, 0, SpriteMeshType.FullRect);

            _backMaterial = new Material(shader) { name = "Mirror Pane (Back)" };
            _backMaterial.SetFloat(PartId, 0f);
            _frontMaterial = new Material(shader) { name = "Mirror Pane (Front)" };
            _frontMaterial.SetFloat(PartId, 1f);
            _edgeMaterial = new Material(shader) { name = "Mirror Pane (Edges)" };
            _edgeMaterial.SetFloat(PartId, 2f);
            foreach (var material in new[] { _backMaterial, _frontMaterial })
            {
                material.SetFloat(AspectId, size.x / Mathf.Max(0.01f, size.y));
            }

            _back = Spawn("Pane", _backMaterial, sortingLayerId, figureOrder - 1);
            _front = Spawn("Glass", _frontMaterial, sortingLayerId, figureOrder + 1);
            Apply(0f, 0f);
        }

        private SpriteRenderer Spawn(string objectName, Material material, int sortingLayerId, int order)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            child.transform.localScale = new Vector3(_size.x, _size.y, 1f);
            var spriteRenderer = child.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = _sprite;
            spriteRenderer.sharedMaterial = material;
            spriteRenderer.sortingLayerID = sortingLayerId;
            spriteRenderer.sortingOrder = order;
            return spriteRenderer;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            _rippleElapsed += Time.deltaTime;
            var ripple = _rippleElapsed < RippleDuration ? 1f - _rippleElapsed / RippleDuration : 0f;

            if (_shatterElapsed >= 0f)
            {
                UpdateShatter(ripple);
                return;
            }

            var height = _openDuration > 0f ? EaseOutBack(Mathf.Clamp01(_elapsed / _openDuration)) : 1f;
            var fade = 1f;
            if (_closeElapsed >= 0f)
            {
                _closeElapsed += Time.deltaTime;
                var closed = _closeDuration > 0f ? Mathf.Clamp01(_closeElapsed / _closeDuration) : 1f;
                height *= 1f - closed * closed;
                fade = 1f - closed;
                if (closed >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            transform.localScale = new Vector3(1f, height, 1f);
            Apply(fade, ripple);
        }

        private void UpdateShatter(float ripple)
        {
            var delta = Time.deltaTime;
            _shatterElapsed += delta;
            foreach (var shard in _shards)
            {
                shard.velocity += Vector3.down * (ShatterGravity * delta);
                shard.transform.localPosition += shard.velocity * delta;
                shard.transform.Rotate(0f, 0f, shard.spin * delta);
            }

            var fade = 1f - Mathf.Clamp01((_shatterElapsed - ShatterFadeStart) / (ShatterDuration - ShatterFadeStart));
            Apply(fade, ripple);
            _edgeMaterial.SetFloat(FadeId, fade);
            if (_shatterElapsed >= ShatterDuration)
            {
                Destroy(gameObject);
            }
        }

        private void Apply(float fade, float ripple)
        {
            foreach (var material in new[] { _backMaterial, _frontMaterial })
            {
                material.SetFloat(FadeId, fade);
                material.SetFloat(RippleId, ripple);
                material.SetFloat(RippleTimeId, Mathf.Min(_rippleElapsed, RippleDuration));
            }
        }

        private void OnDestroy()
        {
            foreach (var shard in _shards)
            {
                Destroy(shard.mesh);
            }

            Destroy(_backMaterial);
            Destroy(_frontMaterial);
            Destroy(_edgeMaterial);
            Destroy(_sprite);
            Destroy(_texture);
            if (_figure != null)
            {
                _figure.Release();
                Destroy(_figure);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.4f;
            var u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }
    }
}
