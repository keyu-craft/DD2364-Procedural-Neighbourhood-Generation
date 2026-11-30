# DD2364 Unity Web Integration

Keep the existing Neighbourhood Studio HTML, CSS and JavaScript for the controls. Put the Unity Web canvas in the site's map area. Unity handles drawing, road and building generation, and the Plan and 3D views. The generator preserves the main road and first-level branches. It grows second-level branches from first-level branches and places buildings along the resulting network.

```mermaid
flowchart LR
    accTitle: Neighbourhood Studio Web integration
    accDescr: The webpage sends mode and settings. Unity gets the main road and first-level branches from the sketch, preset or numeric controls. The same generator adds second-level branches and buildings.
    UI["HTML controls"] -->|"mode and settings"| Bridge["Unity controller"]
    Sketch["Sketch input in Unity"] -->|"road coordinates"| Bridge
    Preset["Preset or numeric layout"] -->|"road coordinates"| Bridge
    Bridge -->|"roads and settings"| Generate["C# generators"]
    Generate -->|"second-level branches and buildings"| Canvas["Unity Web canvas"]
```

## Ownership

| Owner | Handoff |
|---|---|
| Keyu, web UI | Keep the mode buttons, settings and toolbar. Load the Unity instance and wire the controls to the C# methods. Show loading, validation and generation feedback. |
| Unity integration teammate | Export a development Web build and attach `GenerationBridge.cs` to an active GameObject named `GenerationBridge` in the startup scene. Connect the bridge to the sketch controller and both generators. |
| Interaction teammate | Expose one primary polyline, zero or more first-level branch polylines, and whether the sketch can be generated. Snap each first-level branch's start point to the main road. Store points in site-local metres on the XZ plane. |
| Road and building algorithm teammates | Accept the resolved road geometry and settings in C#. Use the first-level polylines as the only growth origins for second-level branches. Place buildings along the combined road network. Run the same generators in both modes. |

## Browser to Unity contract

| Unity method | JavaScript argument | Behaviour |
|---|---|---|
| `SetMode` | `"sketch"` or `"parameters"` | Select the road source and set drawing availability. Send the initial mode when Unity loads, then send again on each mode change. |
| `GenerateFromPage` | A JSON string | Resolve the main road and first-level branch polylines, then generate second-level branches and buildings. Replace previous generated geometry for the active mode and keep its input roads. |
| `ResetFromPage` | `"sketch"` or `"parameters"` | In sketch mode, clear the sketch and its results. In parameter mode, clear generated geometry and retain the current input layout. |

If the integrated page keeps the existing view and edit buttons, wire them to `SetView("plan")`, `SetView("volume")`, `UndoStroke()` and `LoadExample()` on the same GameObject. Enable drawing only in Sketch-guided Plan view.

- **Sketch-guided** reads the main road and first-level branches stored by the Unity sketch controller.
- **Parameter-only** opens with the main road and first-level branch controls visible and filled with the comparison preset. When the user edits the road geometry, send the coordinates computed by the browser in `roadLayout`. For a live preview, send `JSON.stringify({ useCustomRoadLayout, roadLayout })` to `SetRoadLayoutFromPage` on valid field changes. Send `useCustomRoadLayout: false` when the user chooses Restore preset.

| Settings field | Type and unit | Example |
|---|---|---:|
| `roadDensity` | Number in 0–1 for second-level branch density | 0.55 |
| `buildingSpacing` | Number in metres, centre to centre | 8 |
| `buildingHeight` | Number in metres on the Unity Y axis | 12 |
| `seed` | Integer between 0 and 2,147,483,647 | 42 |

## Road geometry

The numeric UI accepts a straight main road defined by centre, length and angle or a polyline defined by ordered `(x, z)` points. The built-in Z is one example with four points and three connected segments. Edit the point list to define other shapes. For each first-level branch, enter `distanceAlong`, `length` and `angleDegrees`. Measure the distance in metres along the main polyline from its first point. Measure the signed angle from the main road direction at that point. At a corner, use the incoming segment direction. The browser turns these values into points and checks the site boundary before sending them to Unity.

Both modes produce the same input shape for C#. `primaryRoad` is a point array. `firstLevelBranches` is an array of objects with a `points` array. For custom parameter mode, take these two fields from `requestFor("parameters")` in `web/app.js` and pass them together as `roadLayout`. The example branch starts 18 m along the first segment of the Z.

```json
{
  "primaryRoad": [{"x": 22, "z": 22}, {"x": 98, "z": 22}, {"x": 22, "z": 64}, {"x": 98, "z": 64}],
  "firstLevelBranches": [{"points": [{"x": 40, "z": 22}, {"x": 40, "z": 46}]}]
}
```

Validate preset, sketch and browser inputs on the Unity side. A valid first-level branch starts on the main road. Each generated second-level branch has a first-level parent and starts on that parent's polyline. A main road alone can generate buildings and has no second-level branches. Preserve fixed input geometry when changing the seed or second-level density.

For sketch interaction parity, the web prototype starts strokes within the site, snaps branch starts within 8 m of the main road and requires an actual drag of at least 3 m. A branch must move at least 2.5 m away from the main road. Show the candidate snap point and a short message when a stroke is rejected or interrupted.

```javascript
function sendGenerateToUnity(instance, mode, settings, roadLayout) {
  const useCustomRoadLayout = mode === "parameters" && Boolean(roadLayout);
  const request = { mode, settings, useCustomRoadLayout };
  if (useCustomRoadLayout) request.roadLayout = roadLayout;

  instance.SendMessage(
    "GenerationBridge",
    "GenerateFromPage",
    JSON.stringify(request)
  );
}
```

Use the loader script and configuration from the matching Unity Web build and point it at the map canvas. Give Unity ownership of drawing events and rendering in that canvas. In the integrated version of `web/app.js`, keep `readSettings()` and `preventDefault()` in the form submit flow. Replace the demo generation call and its immediate local result update with `sendGenerateToUnity()` and the state callback described below. Keep Generate disabled until the promise from `createUnityInstance` resolves. Unity's `SendMessage` accepts a single string argument, which carries the JSON. [Unity Web templates](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-templates.html) · [Call Unity C# from JavaScript](https://docs.unity3d.com/6000.0/Documentation/Manual/web-interacting-browser-unity-to-js.html)

In the Unity Web build, set `WebGLInput.captureAllKeyboardInput = false` so the Seed and numeric road fields receive keyboard input when focused. [Unity Web keyboard focus](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-input.html)

## First browser test

1. Save the C# example below as `GenerationBridge.cs`. Attach it to the active `GenerationBridge` GameObject in a scene included in the Web build.
2. In Unity 6, add Web Build Support and select the Web profile under **File → Build Profiles**. Use **Build and Run** and open the resulting HTTP preview. [Unity Web build and test workflow](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/webgl/intro/gettingstarted)
3. Add a temporary button to the Web host page or use the existing Generate handler. Once the Unity instance is ready, call `sendGenerateToUnity` with `"parameters"` and the four example settings. Clicking once should produce one `Bridge received` log in the browser developer console. Change the seed from 42 to 43 and repeat.
4. After the log check, connect the real sketch controller and generators. Use a Unity Web `.jslib` callback to give the webpage the active mode, `canGenerate`, result counts and any validation message. Keep Generate disabled until Unity is ready and the active mode has usable input. [Call JavaScript from Unity C#](https://docs.unity3d.com/6000.0/Documentation/Manual/web-interacting-browser-js-to-unity.html)

```csharp
using System;
using UnityEngine;

public sealed class GenerationBridge : MonoBehaviour
{
    [Serializable]
    private sealed class WebRequest
    {
        public string mode;
        public Settings settings;
        public bool useCustomRoadLayout;
        public RoadLayout roadLayout;
    }

    [Serializable]
    private sealed class Settings
    {
        public float roadDensity;
        public float buildingSpacing;
        public float buildingHeight;
        public int seed;
    }

    [Serializable]
    private sealed class RoadLayout
    {
        public RoadPoint[] primaryRoad;
        public Branch[] firstLevelBranches;
    }

    [Serializable]
    private struct RoadPoint
    {
        public float x;
        public float z;
    }

    [Serializable]
    private sealed class Branch
    {
        public RoadPoint[] points;
    }

    public void GenerateFromPage(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            Debug.LogError("Missing generation request.");
            return;
        }

        WebRequest request;
        try
        {
            request = JsonUtility.FromJson<WebRequest>(json);
        }
        catch (ArgumentException)
        {
            Debug.LogError("Invalid generation JSON.");
            return;
        }

        if (request?.settings == null || (request.mode != "sketch" && request.mode != "parameters"))
        {
            Debug.LogError("Invalid generation settings or mode.");
            return;
        }

        if (request.useCustomRoadLayout &&
            (request.mode != "parameters" || request.roadLayout?.primaryRoad == null || request.roadLayout.primaryRoad.Length < 2))
        {
            Debug.LogError("A custom layout needs at least two main road points in parameter mode.");
            return;
        }

        Debug.Log("Bridge received " + JsonUtility.ToJson(request));
    }
}
```

This component confirms the transport and field names. Connect the generator after the browser log check and validate parameter ranges and road geometry on the Unity side. [Unity JSON serialization](https://docs.unity3d.com/6000.0/Documentation/Manual/json-serialization.html)

## Integrated acceptance checks

- In Sketch-guided mode, generate from a main road alone and confirm the second-level branch count is zero. Then add a first-level branch and confirm each new second-level branch starts on it.
- In Parameter-only mode, generate from the fixed layout with the same settings. In the numeric layout, enter four Z-shaped points and verify a branch with `distanceAlong` of 82 m starts 6 m into the diagonal segment of the example above.
- Repeat generation with the same road geometry, settings and seed. The output should repeat, with a single set of generated objects.
- Switch modes and check that the source road and drawing behaviour agree with the selected mode. Reset each mode and confirm its expected behaviour.
