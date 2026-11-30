"use strict";

const sketchGeometry = (() => {
  const minimumRoadLength = 3;

  function distance(start, end) {
    return Math.hypot(end.x - start.x, end.z - start.z);
  }

  function project(point, start, end) {
    const dx = end.x - start.x;
    const dz = end.z - start.z;
    const lengthSquared = dx * dx + dz * dz;
    if (!lengthSquared) return start;
    const fraction = Math.max(0, Math.min(1, ((point.x - start.x) * dx + (point.z - start.z) * dz) / lengthSquared));
    return { x: start.x + fraction * dx, z: start.z + fraction * dz };
  }

  function nearestOnPath(point, path) {
    let bestPoint = null;
    let bestDistance = Infinity;
    for (let index = 1; index < path.length; index += 1) {
      const candidate = project(point, path[index - 1], path[index]);
      const offset = distance(point, candidate);
      if (offset >= bestDistance) continue;
      bestPoint = candidate;
      bestDistance = offset;
    }
    return { point: bestPoint, distance: bestDistance };
  }

  function pathLength(path) {
    return path.slice(1).reduce((sum, point, index) => sum + distance(path[index], point), 0);
  }

  function simplify(path, tolerance) {
    if (path.length <= 2) return path.slice();
    const start = path[0];
    const end = path.at(-1);
    let farthest = -1;
    let offset = tolerance;
    for (let index = 1; index < path.length - 1; index += 1) {
      const error = distance(path[index], project(path[index], start, end));
      if (error <= offset) continue;
      offset = error;
      farthest = index;
    }
    if (farthest < 0) return [start, end];
    return [
      ...simplify(path.slice(0, farthest + 1), tolerance).slice(0, -1),
      ...simplify(path.slice(farthest), tolerance),
    ];
  }

  function roadFromParameters({ centerX, centerZ, length, angleDegrees }, site) {
    if (![centerX, centerZ, length, angleDegrees].every(Number.isFinite) || length <= 0) return [];
    const angleRadians = angleDegrees * Math.PI / 180;
    const halfX = Math.cos(angleRadians) * length / 2;
    const halfZ = Math.sin(angleRadians) * length / 2;
    const points = [
      { x: centerX - halfX, z: centerZ - halfZ },
      { x: centerX + halfX, z: centerZ + halfZ },
    ].map(({ x, z }) => ({ x: Math.round(x * 100) / 100, z: Math.round(z * 100) / 100 }));
    return points.every(point => withinSite(point, site)) ? points : [];
  }

  function withinSite({ x, z }, site, margin = 0) {
    return x >= margin && x <= site.width - margin && z >= margin && z <= site.depth - margin;
  }

  function pointAlongPath(path, distanceAlong) {
    if (!Number.isFinite(distanceAlong) || distanceAlong < 0) return null;
    let remaining = distanceAlong;
    for (let index = 1; index < path.length; index += 1) {
      const start = path[index - 1];
      const end = path[index];
      const length = distance(start, end);
      if (!length) continue;
      if (remaining <= length) {
        const fraction = remaining / length;
        return {
          point: { x: start.x + (end.x - start.x) * fraction, z: start.z + (end.z - start.z) * fraction },
          heading: Math.atan2(end.z - start.z, end.x - start.x),
        };
      }
      remaining -= length;
    }
    return null;
  }

  function branchFromParameters(primaryRoad, { distanceAlong, length, angleDegrees }, site) {
    const origin = pointAlongPath(primaryRoad, distanceAlong);
    if (!origin || !Number.isFinite(length) || length < minimumRoadLength || !Number.isFinite(angleDegrees)) return [];
    const angle = origin.heading + angleDegrees * Math.PI / 180;
    const { x, z } = origin.point;
    const round = value => Math.round(value * 100) / 100;
    const end = { x: round(x + Math.cos(angle) * length), z: round(z + Math.sin(angle) * length) };
    return withinSite(end, site) ? [origin.point, end] : [];
  }

  return { distance, nearestOnPath, pathLength, project, simplify, roadFromParameters, branchFromParameters, withinSite, minimumRoadLength };
})();
