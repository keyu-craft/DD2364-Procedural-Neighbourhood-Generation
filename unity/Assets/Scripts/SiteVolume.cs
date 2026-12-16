using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    internal sealed class SiteVolume
    {
        private const float DefaultYaw = -38f;
        private const float DefaultPitch = 37f;
        private const float DefaultZoom = 1f;
        private const float MinPitch = 18f;
        private const float MaxPitch = 82f;
        private const float MinZoom = 0.35f;
        private const float MaxZoom = 1.8f;
        private const int SiteLayer = 20;

        private readonly Camera camera;
        private readonly Transform model;
        private readonly VisualElement map;
        private readonly Material material;
        private readonly Mesh boxMesh;
        private readonly Mesh junctionMesh;
        private readonly MaterialPropertyBlock colour = new();
        private readonly int colourId = Shader.PropertyToID("_Color");
        private RenderTexture texture;

        private float yaw = DefaultYaw;
        private float pitch = DefaultPitch;
        private float zoom = DefaultZoom;
        private Vector2 panOffset = Vector2.zero;
        private int activePointer = -1;
        private int activeButton = -1;
        private Vector2 lastPointerPosition;

        public SiteVolume(Transform parent, VisualElement map, Material material, Mesh boxMesh)
        {
            this.map = map;
            this.material = material;
            this.boxMesh = boxMesh;
            junctionMesh = CreateJunctionMesh();

            model = new GameObject("Generated site").transform;
            model.SetParent(parent, false);

            var cameraObject = new GameObject("Site camera");
            cameraObject.transform.SetParent(parent, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(242, 244, 247, 255);
            camera.orthographic = true;
            camera.cullingMask = 1 << SiteLayer;
            float span = Mathf.Max(RoadLayout.Width, RoadLayout.Depth);
            camera.farClipPlane = Mathf.Max(1000f, span * 6f);
            UpdateCameraTransform();

            var lightObject = new GameObject("Site light");
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.cullingMask = 1 << SiteLayer;

            map.RegisterCallback<PointerDownEvent>(OnPointerDown);
            map.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            map.RegisterCallback<PointerUpEvent>(OnPointerUp);
            map.RegisterCallback<PointerCancelEvent>(evt => ReleasePointer(evt.pointerId));
            map.RegisterCallback<PointerCaptureOutEvent>(evt => ReleasePointer(evt.pointerId));
            map.RegisterCallback<WheelEvent>(OnWheel);
        }

        public void Show(bool visible, RoadLayout roads, GeneratedLayout generated)
        {
            camera.enabled = visible;
            if (!visible)
            {
                ReleasePointer(activePointer);
                map.style.backgroundImage = StyleKeyword.None;
                return;
            }

            Resize();
            UpdateCameraTransform();
            UpdateCameraZoom();
            Render(roads, generated);
        }

        public void Resize()
        {
            if (!camera.enabled)
                return;
            Rect rect = map.contentRect;
            if (!float.IsFinite(rect.width) || !float.IsFinite(rect.height) || rect.width < 1f || rect.height < 1f)
                return;

            float scale = Mathf.Min(1.25f, 1536f / Mathf.Max(rect.width, rect.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * scale));
            if (texture != null && texture.width == width && texture.height == height)
            {
                UpdateCameraZoom();
                return;
            }

            ReleaseRenderTexture();
            texture = new RenderTexture(width, height, 24) { name = "Neighbourhood viewport" };
            camera.targetTexture = texture;
            camera.aspect = (float)width / height;
            UpdateCameraZoom();
            map.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(texture));
        }

        public void ZoomBy(float factor)
        {
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            UpdateCameraZoom();
        }

        public void ResetView()
        {
            yaw = DefaultYaw;
            pitch = DefaultPitch;
            zoom = DefaultZoom;
            panOffset = Vector2.zero;
            UpdateCameraTransform();
            UpdateCameraZoom();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (!camera.enabled || activePointer != -1 || evt.target != map)
                return;

            if (evt.button == 0 && evt.clickCount == 2)
            {
                ResetView();
                evt.StopPropagation();
                return;
            }

            if (evt.button != 0 && evt.button != 1 && evt.button != 2)
                return;

            activePointer = evt.pointerId;
            activeButton = evt.button;
            lastPointerPosition = evt.localPosition;
            map.CapturePointer(activePointer);
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!camera.enabled || evt.pointerId != activePointer)
                return;

            Vector2 delta = (Vector2)evt.localPosition - lastPointerPosition;
            lastPointerPosition = evt.localPosition;

            if (activeButton == 0)
            {
                yaw += delta.x * 0.4f;
                pitch = Mathf.Clamp(pitch + delta.y * 0.35f, MinPitch, MaxPitch);
            }
            else
            {
                Vector3 right = camera.transform.right;
                right.y = 0f;
                right.Normalize();
                Vector3 forward = camera.transform.forward;
                forward.y = 0f;
                forward.Normalize();

                float unitsPerPixel = (camera.orthographicSize * 2f) / Mathf.Max(1f, map.contentRect.height);
                Vector3 move = (-right * delta.x + forward * delta.y) * unitsPerPixel;
                panOffset.x = Mathf.Clamp(panOffset.x + move.x, -RoadLayout.Width * 0.45f, RoadLayout.Width * 0.45f);
                panOffset.y = Mathf.Clamp(panOffset.y + move.z, -RoadLayout.Depth * 0.45f, RoadLayout.Depth * 0.45f);
            }

            UpdateCameraTransform();
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != activePointer)
                return;

            ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnWheel(WheelEvent evt)
        {
            if (!camera.enabled || Mathf.Abs(evt.delta.y) < 0.001f)
                return;

            float factor = evt.delta.y > 0f ? 1.12f : 0.89f;
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            UpdateCameraZoom();
            evt.StopPropagation();
        }

        private void ReleasePointer(int pointerId)
        {
            if (pointerId < 0 || pointerId != activePointer)
                return;

            activePointer = -1;
            activeButton = -1;
            if (map.HasPointerCapture(pointerId))
                map.ReleasePointer(pointerId);
        }

        private void UpdateCameraTransform()
        {
            float span = Mathf.Max(RoadLayout.Width, RoadLayout.Depth);
            camera.farClipPlane = Mathf.Max(1000f, span * 6f);
            float distance = span * 1.85f;
            float yawRad = yaw * Mathf.Deg2Rad;
            float pitchRad = pitch * Mathf.Deg2Rad;

            Vector3 target = new(RoadLayout.Width / 2f + panOffset.x, 4f, RoadLayout.Depth / 2f + panOffset.y);
            Vector3 offset = new(
                Mathf.Cos(pitchRad) * Mathf.Sin(yawRad) * distance,
                Mathf.Sin(pitchRad) * distance,
                Mathf.Cos(pitchRad) * Mathf.Cos(yawRad) * distance);
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
            if (camera.enabled)
                map.MarkDirtyRepaint();
        }

        private void UpdateCameraZoom()
        {
            if (camera == null || camera.aspect <= 0f)
                return;

            float halfDiagonal = Mathf.Sqrt(RoadLayout.Width * RoadLayout.Width + RoadLayout.Depth * RoadLayout.Depth) * 0.5f;
            float baseSize = Mathf.Max(halfDiagonal * 0.72f, (halfDiagonal * 0.98f) / camera.aspect);
            camera.orthographicSize = baseSize * zoom;
            if (camera.enabled)
                map.MarkDirtyRepaint();
        }

        private void Render(RoadLayout roads, GeneratedLayout generated)
        {
            foreach (Transform child in model)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            MeshObject("Site", boxMesh, new Vector3(RoadLayout.Width / 2f, -0.3f, RoadLayout.Depth / 2f),
                new Vector3(RoadLayout.Width, 0.6f, RoadLayout.Depth), Quaternion.identity, SitePlan.SiteColour, false);

            RoadBoxes(DemoGenerator.Segments(roads.Main, DemoGenerator.MainWidth), SitePlan.MainColour, 0.1f);
            foreach (var main in roads.AdditionalMain)   // temporary
                RoadBoxes(DemoGenerator.Segments(main, DemoGenerator.MainWidth), SitePlan.MainColour, 0.1f);
            foreach (var branch in roads.Branches)
                RoadBoxes(DemoGenerator.Segments(branch, DemoGenerator.BranchWidth), SitePlan.BranchColour, 0.07f);
            if (generated == null)
                return;

            RoadBoxes(generated.Secondary, SitePlan.SecondaryColour, 0.04f);
            foreach (var block in generated.Buildings)
            {
                MeshObject("Building", boxMesh, new Vector3(block.Centre.x, block.Height / 2f, block.Centre.y),
                    new Vector3(block.Width, block.Height, block.Depth), Heading(block.Direction), SitePlan.BuildingColour, true);
            }
        }

        private void RoadBoxes(IEnumerable<RoadSegment> roads, Color tint, float elevation)
        {
            var junctions = new Dictionary<Vector2Int, (Vector2 Position, float Radius)>();
            foreach (var road in roads)
            {
                Vector2 centre = (road.Start + road.End) / 2f;
                MeshObject("Road", boxMesh, new Vector3(centre.x, elevation, centre.y),
                    new Vector3(road.Length, 0.1f, road.Width), Heading(road.Direction), tint, false);

                float radius = road.Width / 2f;
                RecordJunction(junctions, road.Start, radius);
                RecordJunction(junctions, road.End, radius);
            }

            // Circular caps close corners and intersections smoothly without coplanar Z-fighting.
            float capHeight = elevation + 0.052f;
            foreach (var entry in junctions.Values)
            {
                MeshObject("Junction", junctionMesh, new Vector3(entry.Position.x, capHeight, entry.Position.y),
                    new Vector3(entry.Radius, 1f, entry.Radius), Quaternion.identity, tint, false);
            }
        }

        private static void RecordJunction(Dictionary<Vector2Int, (Vector2 Position, float Radius)> junctions,
            Vector2 point, float radius)
        {
            var key = new Vector2Int(Mathf.RoundToInt(point.x * 20f), Mathf.RoundToInt(point.y * 20f));
            if (junctions.TryGetValue(key, out var existing))
            {
                if (radius > existing.Radius)
                    junctions[key] = (existing.Position, radius);
            }
            else
            {
                junctions[key] = (point, radius);
            }
        }

        private static Quaternion Heading(Vector2 direction) =>
            Quaternion.AngleAxis(-Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Vector3.up);

        private void MeshObject(string name, Mesh mesh, Vector3 centre, Vector3 size, Quaternion rotation, Color tint, bool castShadows)
        {
            var item = new GameObject(name);
            item.layer = SiteLayer;
            item.transform.SetParent(model, false);
            item.transform.SetPositionAndRotation(centre, rotation);
            item.transform.localScale = size;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            colour.SetColor(colourId, tint);
            renderer.SetPropertyBlock(colour);
        }

        private static Mesh CreateJunctionMesh()
        {
            const int sides = 24;
            var vertices = new Vector3[sides + 1];
            var normals = new Vector3[sides + 1];
            var uv = new Vector2[sides + 1];
            var triangles = new int[sides * 3];
            normals[0] = Vector3.up;
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                normals[i + 1] = Vector3.up;
                uv[i + 1] = new Vector2(vertices[i + 1].x, vertices[i + 1].z) / 2f + uv[0];
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh
            {
                name = "Studio junction (runtime)",
                hideFlags = HideFlags.DontSave,
                vertices = vertices,
                normals = normals,
                uv = uv,
                triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ReleaseRenderTexture()
        {
            if (camera != null)
                camera.targetTexture = null;
            if (texture == null)
                return;
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }

        public void ReleaseTexture()
        {
            ReleasePointer(activePointer);
            ReleaseRenderTexture();
            if (junctionMesh != null)
                Object.Destroy(junctionMesh);
        }
    }
}
