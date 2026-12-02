using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    internal sealed class SiteVolume
    {
        private readonly Camera camera;
        private readonly Transform model;
        private readonly VisualElement map;
        private readonly Material material;
        private readonly MaterialPropertyBlock colour = new();
        private readonly int colourId = Shader.PropertyToID("_Color");
        private RenderTexture texture;
        private const int SiteLayer = 20;

        public SiteVolume(Transform parent, VisualElement map, Material material)
        {
            this.map = map;
            this.material = material;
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
            Vector3 target = new(RoadLayout.Width / 2f, 4f, RoadLayout.Depth / 2f);
            camera.transform.position = target + new Vector3(-108f, 132f, 137f);
            camera.transform.LookAt(target);

            var lightObject = new GameObject("Site light");
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.cullingMask = 1 << SiteLayer;
        }

        public void Show(bool visible, RoadLayout roads, GeneratedLayout generated)
        {
            camera.enabled = visible;
            if (!visible)
            {
                map.style.backgroundImage = StyleKeyword.None;
                return;
            }

            Resize();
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
                return;

            ReleaseTexture();
            texture = new RenderTexture(width, height, 24) { name = "Neighbourhood viewport" };
            camera.targetTexture = texture;
            camera.aspect = (float)width / height;
            camera.orthographicSize = Mathf.Max(53f, 83f / camera.aspect);
            map.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(texture));
        }

        private void Render(RoadLayout roads, GeneratedLayout generated)
        {
            foreach (Transform child in model)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            Box("Site", new Vector3(RoadLayout.Width / 2f, -0.3f, RoadLayout.Depth / 2f),
                new Vector3(RoadLayout.Width, 0.6f, RoadLayout.Depth), Quaternion.identity, SitePlan.SiteColour);
            RoadBoxes(DemoGenerator.Segments(roads.Main, DemoGenerator.MainWidth), SitePlan.MainColour, 0.1f);
            foreach (var branch in roads.Branches)
                RoadBoxes(DemoGenerator.Segments(branch, DemoGenerator.BranchWidth), SitePlan.BranchColour, 0.07f);
            if (generated == null)
                return;
            RoadBoxes(generated.Secondary, SitePlan.SecondaryColour, 0.04f);
            foreach (var block in generated.Buildings)
            {
                Box("Building", new Vector3(block.Centre.x, block.Height / 2f, block.Centre.y),
                    new Vector3(block.Width, block.Height, block.Depth), Heading(block.Direction), SitePlan.BuildingColour);
            }
        }

        private void RoadBoxes(System.Collections.Generic.IEnumerable<RoadSegment> roads, Color tint, float elevation)
        {
            foreach (var road in roads)
            {
                Vector2 centre = (road.Start + road.End) / 2f;
                Box("Road", new Vector3(centre.x, elevation, centre.y), new Vector3(road.Length + 0.12f, 0.1f, road.Width),
                    Heading(road.Direction), tint);
            }
        }

        private static Quaternion Heading(Vector2 direction) =>
            Quaternion.AngleAxis(-Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Vector3.up);

        private void Box(string name, Vector3 centre, Vector3 size, Quaternion rotation, Color tint)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = SiteLayer;
            box.transform.SetParent(model, false);
            box.transform.SetPositionAndRotation(centre, rotation);
            box.transform.localScale = size;
            if (box.TryGetComponent(out Collider collider))
                collider.enabled = false;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            colour.SetColor(colourId, tint);
            renderer.SetPropertyBlock(colour);
        }

        public void ReleaseTexture()
        {
            if (camera != null)
                camera.targetTexture = null;
            if (texture == null)
                return;
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }
    }
}
