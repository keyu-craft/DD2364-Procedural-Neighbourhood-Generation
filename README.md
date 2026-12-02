# DD2364 Procedural Neighbourhood Generation

Neighbourhood Studio is a Unity prototype for comparing sketch-guided and parameter-only street layouts. Draw or define a main road and first-level branches, then generate second-level streets and buildings. Preview the result in Plan or 3D.

[Open the browser demo](https://dd2364-neighbourhood-studio.vercel.app/)

## Work on the Unity project

Open [`unity/`](unity/) from Unity Hub using Unity **6000.0.85f2**. In Unity, select **Neighbourhood Studio → Open Prototype**, then click **Play**. See the [Unity instructions](unity/README.md) for running, exporting, and updating the browser demo.

The UI and generator communicate directly in C#. The road and building outputs currently come from the sample generator in `unity/Assets/Scripts/DemoGenerator.cs`. The app passes a road layout and four generation settings to that entry point.

## Publish the browser demo

1. Build with **Neighbourhood Studio → Build Web Release** in Unity with Web Build Support installed.
2. Copy the build output from `unity/Builds/web-unity/` into the repository's `web-unity/`, replacing the previous output.
3. Commit both the source and build changes on a branch and test the Vercel preview. Vercel deploys `main` to the production URL.

`web/` contains the first HTML/CSS/JavaScript prototype. The [hybrid integration notes](docs/UNITY_WEB_INTEGRATION.md) describe the earlier option of embedding Unity in that page.
