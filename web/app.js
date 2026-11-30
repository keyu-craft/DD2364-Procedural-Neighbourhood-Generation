"use strict";

const byId = id => document.getElementById(id);
const canvas = byId("site");
const form = byId("settings-form");
const fields = { density: byId("density"), spacing: byId("spacing"), height: byId("height"), seed: byId("seed") };
const generateButton = byId("generate");
const clearButton = byId("reset");
const undoButton = byId("undo");
const sketchButton = byId("sketch-mode");
const parameterButton = byId("parameter-mode");
const planButton = byId("plan-view");
const volumeButton = byId("volume-view");
const loadExampleButton = byId("load-example");
const roadFields = byId("road-fields");
const roadError = byId("road-error");
const roadShape = byId("main-road-shape");
const restorePresetButton = byId("restore-preset");
const straightRoadFields = byId("straight-road-fields");
const polylineFields = byId("polyline-fields");
const primaryPoints = byId("primary-points");
const branchSpecs = byId("first-level-specs");
const roadInputs = { centerX: byId("road-x"), centerZ: byId("road-z"), length: byId("road-length"), angleDegrees: byId("road-angle") };
const instructions = byId("map-instructions");
const counts = byId("feature-counts");
const status = byId("status");
const site = { width: 120, depth: 86 };
const map = createMap(canvas, site);
const { minimumRoadLength } = sketchGeometry;
const branchSnapDistance = 8;
const branchDepartureDistance = 2.5;
const presetLayout = readRoadLayout();
const examplePaths = [
  [{ x: 9, z: 54 }, { x: 40, z: 49 }, { x: 73, z: 50 }, { x: 110, z: 40 }],
  [{ x: 40, z: 49 }, { x: 37, z: 29 }, { x: 42, z: 17 }],
  [{ x: 73, z: 50 }, { x: 78, z: 66 }, { x: 76, z: 77 }],
];
const sketchPaths = [];
const layouts = { sketch: null, parameters: null };
const emptyResult = { secondLevelBranches: [], buildings: [] };
let mode = "sketch";
let view = "plan";
let activeStroke = null;
let keyboardCursor = null;
let snapPoint = null;
let parameterLayout = presetLayout;

function readSettings() {
  return {
    roadDensity: fields.density.valueAsNumber / 100,
    buildingSpacing: fields.spacing.valueAsNumber,
    buildingHeight: fields.height.valueAsNumber,
    seed: fields.seed.valueAsNumber,
  };
}

function requestFor(whichMode, settings) {
  const roads = whichMode === "sketch" ? {
    primaryRoad: sketchPaths[0] ?? [],
    firstLevelBranches: sketchPaths.slice(1).map(points => ({ points })),
  } : parameterLayout;
  return {
    mode: whichMode,
    site,
    ...roads,
    settings,
  };
}

function generate(whichMode, settings) {
  // Replace this sample call when connecting the UI to the real Unity Web build.
  const result = demoGenerator.generate(requestFor(whichMode, settings));
  layouts[whichMode] = { result, settings };
}

function drawable() {
  return mode === "sketch" && view === "plan";
}

function drawMap() {
  const { primaryRoad, firstLevelBranches } = requestFor(mode);
  const result = layouts[mode]?.result ?? emptyResult;
  map.show({ primaryRoad, firstLevelBranches: firstLevelBranches.map(branch => branch.points), result, view, activeStroke, keyboardCursor, snapPoint });
}

function updateInstructions() {
  if (mode === "parameters") {
    instructions.textContent = "Edit the main road and first-level branches in Road geometry.";
  } else if (view === "volume") {
    instructions.textContent = "Switch to Plan to edit the sketch.";
  } else {
    instructions.textContent = "Drag inside the site. Start first-level branches near the main road.";
  }
}

function featureLabel(count, singular, plural = singular + "s") {
  return count + " " + (count === 1 ? singular : plural);
}

function syncRoadControls() {
  byId("road-parameters").hidden = mode !== "parameters";
  roadFields.disabled = mode !== "parameters";
  straightRoadFields.hidden = roadShape.value !== "straight";
  straightRoadFields.disabled = straightRoadFields.hidden;
  polylineFields.hidden = !straightRoadFields.hidden;
}

function refreshControls() {
  const usesParameters = mode === "parameters";
  syncRoadControls();
  const request = requestFor(mode, readSettings());
  byId("density-value").value = fields.density.value + "%";
  byId("spacing-value").value = fields.spacing.value + " m";
  byId("height-value").value = fields.height.value + " m";
  generateButton.disabled = request.primaryRoad.length < 2 || !fields.seed.validity.valid;
  restorePresetButton.disabled = parameterLayout === presetLayout;
  undoButton.hidden = usesParameters;
  undoButton.disabled = !sketchPaths.length;
  loadExampleButton.hidden = usesParameters || sketchPaths.length > 0;
  clearButton.textContent = mode === "sketch" ? "Clear sketch" : "Clear result";
  clearButton.disabled = mode === "sketch" ? !sketchPaths.length : !layouts.parameters;
  const result = layouts[mode]?.result ?? emptyResult;
  counts.textContent = featureLabel(result.secondLevelBranches.length, "second-level branch", "second-level branches")
    + " · " + featureLabel(result.buildings.length, "building");
  sketchButton.setAttribute("aria-pressed", String(mode === "sketch"));
  parameterButton.setAttribute("aria-pressed", String(mode === "parameters"));
  planButton.setAttribute("aria-pressed", String(view === "plan"));
  volumeButton.setAttribute("aria-pressed", String(view === "volume"));
  canvas.dataset.drawable = String(drawable());
  canvas.tabIndex = drawable() ? 0 : -1;
  byId("generation-input").textContent = JSON.stringify(request, null, 2);
  updateInstructions();
  drawMap();
}

function readNumberRows(input, columns, label) {
  return input.value.trim().split(/\r?\n/).filter(line => line.trim()).map((line, index) => {
    const cells = line.split(",").map(cell => cell.trim());
    const numbers = cells.map(Number);
    if (cells.length !== columns || cells.some(cell => !cell) || !numbers.every(Number.isFinite)) {
      throw new Error(label + " " + (index + 1) + " needs " + columns + " comma-separated numbers.");
    }
    return numbers;
  });
}

function readRoadLayout() {
  let primaryRoad;
  if (roadShape.value === "straight") {
    const inputs = Object.entries(roadInputs);
    if (inputs.some(([, input]) => !input.validity.valid)) throw new Error("Enter a valid centre, length and angle.");
    const spec = Object.fromEntries(inputs.map(([key, input]) => [key, input.valueAsNumber]));
    primaryRoad = sketchGeometry.roadFromParameters(spec, site);
    if (!primaryRoad.length) throw new Error("The main road must fit inside the site.");
  } else {
    primaryRoad = readNumberRows(primaryPoints, 2, "Main road point").map(([x, z]) => ({ x, z }));
    if (primaryRoad.length < 2) throw new Error("Enter at least two main road points.");
    if (!primaryRoad.every(point => sketchGeometry.withinSite(point, site))) {
      throw new Error("All main road points must fit inside the site.");
    }
    if (primaryRoad.slice(1).some((point, index) => sketchGeometry.distance(point, primaryRoad[index]) === 0)) {
      throw new Error("Consecutive main road points must be distinct.");
    }
  }
  const mainLength = sketchGeometry.pathLength(primaryRoad);
  if (mainLength < minimumRoadLength) throw new Error("The main road must be at least " + minimumRoadLength + " m long.");
  const firstLevelBranches = readNumberRows(branchSpecs, 3, "First-level branch")
    .map(([distanceAlong, length, angleDegrees], index) => {
      const label = "First-level branch " + (index + 1);
      if (distanceAlong < 0 || distanceAlong > mainLength) throw new Error(label + " must start along the main road.");
      if (length < minimumRoadLength) throw new Error(label + " must be at least " + minimumRoadLength + " m long.");
      if (Math.abs(angleDegrees) > 180 || Math.abs(Math.sin(angleDegrees * Math.PI / 180)) < 1e-8) {
        throw new Error(label + " needs a non-parallel angle between −180° and 180°.");
      }
      const points = sketchGeometry.branchFromParameters(primaryRoad, { distanceAlong, length, angleDegrees }, site);
      if (!points.length) throw new Error(label + " must fit inside the site.");
      return { points };
    });
  return { primaryRoad, firstLevelBranches };
}

function updateParameterRoad(usePreset = false) {
  let error = "";
  try {
    parameterLayout = usePreset ? presetLayout : readRoadLayout();
  } catch (problem) {
    parameterLayout = { primaryRoad: [], firstLevelBranches: [] };
    error = problem.message;
  }
  roadError.textContent = error;
  roadError.hidden = !error;
  layouts.parameters = null;
  status.textContent = "";
}

function branchAnchor(point) {
  if (!point || !sketchPaths.length) return null;
  const nearest = sketchGeometry.nearestOnPath(point, sketchPaths[0]);
  return nearest.distance <= branchSnapDistance ? nearest.point : null;
}

function beginStroke(point, pointerId) {
  const anchor = sketchPaths.length ? branchAnchor(point) : point;
  snapPoint = null;
  if (!anchor) {
    status.textContent = "Start the branch within " + branchSnapDistance + " m of the main road.";
    return false;
  }
  status.textContent = "";
  activeStroke = { points: [anchor], pointerId, lastInputPoint: point, travelled: 0 };
  return true;
}

function trackStroke(point, final = false) {
  activeStroke.travelled += sketchGeometry.distance(activeStroke.lastInputPoint, point);
  activeStroke.lastInputPoint = point;
  const points = activeStroke.points;
  if (!activeStroke.travelled || sketchGeometry.distance(points.at(-1), point) < (final ? 0.01 : 0.6)) return;
  if (points.length >= 720) activeStroke.points = points.filter((_, index) => index % 2 === 0 || index === points.length - 1);
  activeStroke.points.push(point);
}

function finishStroke() {
  const path = sketchGeometry.simplify(activeStroke.points, 1.1);
  const { travelled } = activeStroke;
  activeStroke = null;
  if (travelled < minimumRoadLength || sketchGeometry.pathLength(path) < minimumRoadLength) {
    status.textContent = "Drag at least " + minimumRoadLength + " m to save a road.";
    drawMap();
    return;
  }
  const addedMainRoad = !sketchPaths.length;
  if (!addedMainRoad && !path.some(point => sketchGeometry.nearestOnPath(point, sketchPaths[0]).distance >= branchDepartureDistance)) {
    status.textContent = "Extend the branch at least " + branchDepartureDistance + " m away from the main road.";
    drawMap();
    return;
  }
  sketchPaths.push(path);
  layouts.sketch = null;
  status.textContent = addedMainRoad
    ? "Main road ready."
    : featureLabel(sketchPaths.length - 1, "first-level branch", "first-level branches") + " saved.";
  refreshControls();
}

canvas.addEventListener("pointerdown", event => {
  if (!drawable() || event.button !== 0 || !event.isPrimary || activeStroke) return;
  const point = map.pointAt(event.clientX, event.clientY);
  if (!point) {
    status.textContent = "Start inside the site boundary.";
    return;
  }
  keyboardCursor = null;
  canvas.focus({ preventScroll: true });
  if (!beginStroke(point, event.pointerId)) {
    drawMap();
    return;
  }
  canvas.setPointerCapture(event.pointerId);
  drawMap();
});

canvas.addEventListener("pointermove", event => {
  if (!drawable()) return;
  if (activeStroke?.pointerId === event.pointerId) {
    const point = map.pointAt(event.clientX, event.clientY, true);
    if (point) {
      trackStroke(point);
      drawMap();
    }
  } else if (!activeStroke) {
    const anchor = branchAnchor(map.pointAt(event.clientX, event.clientY));
    if (anchor || snapPoint) {
      snapPoint = anchor;
      drawMap();
    }
  }
});

canvas.addEventListener("pointerleave", () => {
  if (!snapPoint) return;
  snapPoint = null;
  drawMap();
});

canvas.addEventListener("pointerup", event => {
  if (activeStroke?.pointerId !== event.pointerId) return;
  const point = map.pointAt(event.clientX, event.clientY, true);
  if (point) trackStroke(point, true);
  finishStroke();
});

function interruptPointerStroke(event) {
  if (activeStroke?.pointerId !== event.pointerId) return;
  activeStroke = null;
  status.textContent = "Drawing interrupted. Drag again to save a road.";
  drawMap();
}

canvas.addEventListener("pointercancel", interruptPointerStroke);
canvas.addEventListener("lostpointercapture", interruptPointerStroke);

canvas.addEventListener("keydown", event => {
  if (!drawable() || (activeStroke && activeStroke.pointerId !== null)) return;
  const step = event.shiftKey ? 10 : 2;
  const deltas = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] };
  const delta = deltas[event.key];
  if (!delta && event.key !== " " && event.key !== "Escape") return;
  event.preventDefault();
  if (event.key === "Escape") {
    activeStroke = null;
    keyboardCursor = null;
    snapPoint = null;
  } else {
    keyboardCursor ??= { x: site.width / 2, z: site.depth / 2 };
    if (delta) {
      keyboardCursor = {
        x: Math.max(0, Math.min(site.width, keyboardCursor.x + delta[0])),
        z: Math.max(0, Math.min(site.depth, keyboardCursor.z + delta[1])),
      };
      if (activeStroke) trackStroke(keyboardCursor);
      status.textContent = "Drawing cursor at " + keyboardCursor.x + ", " + keyboardCursor.z + " m.";
    } else if (activeStroke) {
      finishStroke();
    } else if (beginStroke(keyboardCursor, null)) {
      status.textContent = "Stroke started. Move the cursor, then press Space to finish.";
    }
  }
  drawMap();
});

canvas.addEventListener("blur", () => {
  if (activeStroke?.pointerId === null) activeStroke = null;
  keyboardCursor = null;
  drawMap();
});

form.addEventListener("input", event => {
  if (roadFields.contains(event.target)) {
    syncRoadControls();
    updateParameterRoad();
  } else if (layouts[mode]) {
    status.textContent = "Settings changed. Generate to apply them.";
  }
  refreshControls();
});

form.addEventListener("submit", event => {
  event.preventDefault();
  if (generateButton.disabled || !form.reportValidity()) return;
  const settings = readSettings();
  generate(mode, settings);
  const { secondLevelBranches, buildings } = layouts[mode].result;
  status.textContent = !requestFor(mode).firstLevelBranches.length
    ? "Add a first-level branch to grow second-level roads."
    : secondLevelBranches.length || buildings.length
    ? "Layout generated with seed " + settings.seed + "."
    : "No streets or buildings fit. Try a longer road.";
  refreshControls();
});

function changeMode(next) {
  if (mode === next) return;
  mode = next;
  activeStroke = null;
  keyboardCursor = null;
  snapPoint = null;
  const settingsKey = JSON.stringify(readSettings());
  status.textContent = layouts[mode] && settingsKey !== JSON.stringify(layouts[mode].settings)
    ? "Generate again to apply the current settings."
    : "";
  refreshControls();
}

function changeView(next) {
  view = next;
  activeStroke = null;
  keyboardCursor = null;
  snapPoint = null;
  refreshControls();
}

undoButton.addEventListener("click", () => {
  sketchPaths.pop();
  layouts.sketch = null;
  status.textContent = sketchPaths.length ? "Last branch removed." : "Main road removed.";
  changeView("plan");
  canvas.focus();
});

clearButton.addEventListener("click", () => {
  layouts[mode] = null;
  if (mode === "sketch") {
    sketchPaths.length = 0;
    status.textContent = "Sketch cleared.";
    changeView("plan");
    canvas.focus();
  } else {
    status.textContent = "Layout cleared.";
    refreshControls();
    generateButton.focus();
  }
});

restorePresetButton.addEventListener("click", () => {
  roadShape.value = "straight";
  for (const input of [...Object.values(roadInputs), primaryPoints, branchSpecs]) input.value = input.defaultValue;
  updateParameterRoad(true);
  refreshControls();
  roadShape.focus();
});

loadExampleButton.addEventListener("click", () => {
  sketchPaths.push(...examplePaths);
  if (fields.seed.validity.valid) {
    generate("sketch", readSettings());
    status.textContent = "Example loaded.";
  } else {
    status.textContent = "Example sketch loaded. Enter a valid seed to generate.";
  }
  changeView("plan");
  canvas.focus();
});

sketchButton.addEventListener("click", () => changeMode("sketch"));
parameterButton.addEventListener("click", () => changeMode("parameters"));
planButton.addEventListener("click", () => changeView("plan"));
volumeButton.addEventListener("click", () => changeView("volume"));

refreshControls();
