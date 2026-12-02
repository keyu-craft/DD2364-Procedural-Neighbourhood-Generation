# Neighbourhood Studio in Unity

This Unity 6.0 project tests the full interface in Unity. UXML defines the controls and USS styles them. The Generate button passes a typed road layout and four settings to a C# demo generator. The Plan and 3D views display the same result.

## Run in Unity

1. In Unity Hub, choose **Add → Add project from disk** and select this directory. Use Unity **6000.0.85f2** or another compatible Unity 6.0 editor.
2. After import, choose **Neighbourhood Studio → Open Prototype** from the Editor menu and click **Play**. The command opens the Studio scene and restores its UI bindings if needed.
3. Use **Load example**, or draw a main road inside the site and start a first-level branch near it. Press **Generate** and switch between **Plan** and **3D**.
4. Choose **Parameter-only** to try the same generator with the preset layout. To enter a different road, select **Polyline** and edit the points, then click **Generate**.

## Build for the browser

Install **Web Build Support** for the same editor in Unity Hub. From Edit Mode, select **Neighbourhood Studio → Build Web Release**. It exports the Studio scene to `Builds/web-unity/`. To test immediately in a browser, use **File → Build Profiles → Web → Build and Run**. The build needs to be served over HTTP or HTTPS.

To publish a new version, copy the complete output into the Git repository's root `web-unity/` directory, replacing its previous contents. Commit the Unity source changes and the new output together. The existing Vercel project serves that directory when the commit reaches `main`.

## Hand-off

- `Assets/StudioUI/Studio.uxml` and `Studio.uss` define the UI.
- `Assets/Scripts/SitePlan.cs` handles pointer drawing and first-level attachment to the main road.
- `Assets/Scripts/RoadLayout.cs` resolves the numeric input and defines the 120 × 86 m site-local coordinates.
- `Assets/Scripts/NeighbourhoodStudio.cs` reads density, spacing, height and seed and calls `DemoGenerator.Generate`.
- `Assets/Scripts/DemoGenerator.cs` supplies temporary C# roads and buildings for the trial. Its inputs are the types to align with the team's generation code.

| Workstream | Data it owns | How to work independently |
|---|---|---|
| **Drawing engine** | Produces a `RoadLayout` with an ordered main-road polyline and first-level branch polylines. Coordinates are site-local metres, and each branch starts on the main road. | Test drawing, snapping, and undo in Plan with generation idle. |
| **Citygen** | Takes a `RoadLayout` and seed, builds and grows a `RoadGraph`, and passes the generated streets out through `GraphPreviewGenerator`. | Use `Debug.unity` and fixed layouts to inspect candidates, junctions, and site boundaries. |
| **Rendering** | Receives the original `RoadLayout` and `GeneratedLayout.Secondary`. Each generated segment provides a start, an end, and a width. | Use a known layout or a few hand-authored segments to develop road styling and meshes. |
