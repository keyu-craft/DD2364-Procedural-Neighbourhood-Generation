"use strict";

function createMap(canvas, site) {
  const context = canvas.getContext("2d");
  const mapStyle = getComputedStyle(canvas);
  const mapFont = mapStyle.fontFamily;
  const mainRoadColor = mapStyle.getPropertyValue("--main-road").trim();
  const drawnRoadColor = mapStyle.getPropertyValue("--drawn-road").trim();
  const generatedRoadColor = mapStyle.getPropertyValue("--generated-road").trim();
  const buildingOutline = mapStyle.getPropertyValue("--building-outline").trim();
  let layout;
  let scene;
  let width;
  let height;
  const roofs = [mapStyle.getPropertyValue("--building").trim(), "#d1d6df", "#c8d0db", "#b3becd"];
  const corner = (x, z) => ({ x, z });
  const corners = [corner(0, 0), corner(site.width, 0), corner(site.width, site.depth), corner(0, site.depth)];

  function polygon(points, fill, stroke) {
    context.beginPath();
    context.moveTo(points[0].x, points[0].y);
    points.slice(1).forEach(point => context.lineTo(point.x, point.y));
    context.closePath();
    context.fillStyle = fill;
    context.fill();
    if (stroke) {
      context.strokeStyle = stroke;
      context.lineWidth = 1;
      context.stroke();
    }
  }

  function line(points, color, size) {
    if (points.length < 2) return;
    context.beginPath();
    context.moveTo(points[0].x, points[0].y);
    points.slice(1).forEach(point => context.lineTo(point.x, point.y));
    context.strokeStyle = color;
    context.lineWidth = size;
    context.lineJoin = "round";
    context.lineCap = "round";
    context.stroke();
  }

  function projection(view) {
    const volume = view === "volume";
    const worldWidth = site.width + (volume ? site.depth * 0.35 : 0);
    const top = volume ? -25 * 0.76 : 0;
    const worldHeight = (volume ? site.depth * 0.58 : site.depth) - top;
    const margin = width < 480 ? 23 : 43;
    const scale = Math.min((width - margin * 2) / worldWidth, (height - margin * 2) / worldHeight);
    const left = (width - worldWidth * scale) / 2;
    const originY = (height - worldHeight * scale) / 2 - top * scale;
    return {
      scale, left, originY,
      point({ x, z }, elevation = 0) {
        return {
          x: left + (x + (volume ? z * 0.35 : 0)) * scale,
          y: originY + (volume ? z * 0.58 - elevation * 0.76 : z) * scale,
        };
      },
    };
  }

  function drawBuilding(building) {
    const footprint = building.footprint.map(point => layout.point(point));
    const roof = roofs[building.tone % roofs.length];
    if (scene.view === "plan") {
      polygon(footprint, roof, buildingOutline);
      return;
    }
    const top = building.footprint.map(point => layout.point(point, building.height));
    const walls = footprint.map((point, index) => {
      const next = (index + 1) % footprint.length;
      return { base: (point.y + footprint[next].y) / 2, points: [point, footprint[next], top[next], top[index]] };
    }).sort((first, second) => first.base - second.base);
    walls.forEach((wall, index) => polygon(wall.points, index % 2 ? "#a4afbe" : "#8493a7", buildingOutline));
    polygon(top, roof, buildingOutline);
  }

  function drawScale() {
    if (scene.view !== "plan") return;
    const start = layout.point(corner(0, site.depth));
    const bar = layout.scale * 20;
    const y = start.y + 19;
    line([{ x: start.x, y }, { x: start.x + bar, y }], "#60646c", 1.5);
    for (const x of [start.x, start.x + bar]) line([{ x, y: y - 3 }, { x, y: y + 3 }], "#60646c", 1.5);
    context.fillStyle = "#60646c";
    context.font = "13px " + mapFont;
    context.textAlign = "left";
    context.fillText("20 m", start.x + bar + 8, y + 4);
  }

  function paint() {
    if (!scene) return;
    const ratio = window.devicePixelRatio || 1;
    const bounds = canvas.getBoundingClientRect();
    width = bounds.width;
    height = bounds.height;
    if (width < 1 || height < 1) return;
    const pixelWidth = Math.round(width * ratio);
    const pixelHeight = Math.round(height * ratio);
    if (canvas.width !== pixelWidth || canvas.height !== pixelHeight) {
      canvas.width = pixelWidth;
      canvas.height = pixelHeight;
    }
    context.setTransform(ratio, 0, 0, ratio, 0, 0);
    context.clearRect(0, 0, width, height);
    layout = projection(scene.view);

    polygon(corners.map(point => layout.point(point)), "#fff", "#8b8d98");
    for (let x = 10; x < site.width; x += 10) {
      line([layout.point(corner(x, 0)), layout.point(corner(x, site.depth))], "#e8e8ec", 1);
    }
    for (let z = 10; z < site.depth; z += 10) {
      line([layout.point(corner(0, z)), layout.point(corner(site.width, z))], "#e8e8ec", 1);
    }

    for (const street of scene.result.secondLevelBranches) {
      const points = [layout.point(street.start), layout.point(street.end)];
      line(points, generatedRoadColor, street.width * layout.scale);
    }
    for (const branch of scene.firstLevelBranches) {
      const points = branch.map(point => layout.point(point));
      line(points, drawnRoadColor, 3.2 * layout.scale);
    }
    const primary = scene.primaryRoad.map(point => layout.point(point));
    line(primary, mainRoadColor, 4 * layout.scale);
    const orderedBuildings = [...scene.result.buildings].sort((first, second) => {
      const depth = shape => Math.max(...shape.footprint.map(point => point.z));
      return depth(first) - depth(second);
    });
    orderedBuildings.forEach(drawBuilding);

    if (scene.view === "plan") {
      if (scene.snapPoint) {
        const { x, y } = layout.point(scene.snapPoint);
        context.beginPath();
        context.arc(x, y, 4.5, 0, Math.PI * 2);
        context.fillStyle = "#fff";
        context.fill();
        context.strokeStyle = drawnRoadColor;
        context.lineWidth = 2;
        context.stroke();
      }
      if (scene.activeStroke) {
        const preview = scene.activeStroke.points.map(point => layout.point(point));
        line(preview, "#fff", 5);
        line(preview, drawnRoadColor, 2.8);
      }
      if (scene.keyboardCursor) {
        const { x, y } = layout.point(scene.keyboardCursor);
        line([{ x: x - 7, y }, { x: x + 7, y }], mainRoadColor, 2);
        line([{ x, y: y - 7 }, { x, y: y + 7 }], mainRoadColor, 2);
      }
    }
    drawScale();
  }

  new ResizeObserver(paint).observe(canvas);
  document.fonts.ready.then(paint);

  return {
    show(nextScene) {
      scene = nextScene;
      canvas.dataset.view = scene.view;
      paint();
    },
    pointAt(clientX, clientY, clamp = false) {
      if (!layout || scene.view !== "plan") return null;
      const bounds = canvas.getBoundingClientRect();
      const x = (clientX - bounds.left - layout.left) / layout.scale;
      const z = (clientY - bounds.top - layout.originY) / layout.scale;
      if (!clamp && (x < 0 || z < 0 || x > site.width || z > site.depth)) return null;
      return {
        x: Math.round(Math.max(0, Math.min(site.width, x)) * 10) / 10,
        z: Math.round(Math.max(0, Math.min(site.depth, z)) * 10) / 10,
      };
    },
  };
}
