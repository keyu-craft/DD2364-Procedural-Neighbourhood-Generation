"use strict";

const demoGenerator = (() => {
  function seededRandom(seed) {
    let state = seed >>> 0;
    return () => {
      state = (state + 0x6D2B79F5) >>> 0;
      let value = Math.imul(state ^ (state >>> 15), state | 1);
      value ^= value + Math.imul(value ^ (value >>> 7), value | 61);
      return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
    };
  }

  function asRoad(start, end, width) {
    const length = sketchGeometry.distance(start, end);
    if (!length) return null;
    return { start, end, width, length, dx: (end.x - start.x) / length, dz: (end.z - start.z) / length };
  }

  function asRoads(path, width) {
    return path.slice(1).map((end, index) => asRoad(path[index], end, width)).filter(Boolean);
  }

  function pointAlong(road, offset) {
    return { x: road.start.x + road.dx * offset, z: road.start.z + road.dz * offset };
  }

  function distanceToRoad(point, road) {
    const nearest = sketchGeometry.project(point, road.start, road.end);
    return sketchGeometry.distance(point, nearest);
  }

  function crosses(start, end, road) {
    function orientation(a, b, p) {
      return (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);
    }
    const properCrossing = orientation(start, end, road.start) * orientation(start, end, road.end) < 0
      && orientation(road.start, road.end, start) * orientation(road.start, road.end, end) < 0;
    return properCrossing || [road.start, road.end].some(point =>
      sketchGeometry.distance(point, start) > 1e-6
      && sketchGeometry.distance(point, sketchGeometry.project(point, start, end)) < 1e-6
    );
  }

  function growSecondLevel(primary, firstLevel, site, density, random) {
    const branches = [];
    const inputRoads = [...primary, ...firstLevel.flat()];
    const interval = 25 - density * 14;
    firstLevel.forEach((path, parentBranchIndex) => {
      let offset = interval * 0.45;
      for (const road of path) {
        while (offset < road.length) {
          const start = pointAlong(road, offset);
          offset += interval;
          if (!sketchGeometry.withinSite(start, site, 4)) continue;
          if (primary.some(main => distanceToRoad(start, main) < main.width / 2 + 3)) continue;

          for (const side of [-1, 1]) {
            const angle = Math.atan2(road.dz, road.dx) + side * Math.PI / 2 + (random() - 0.5) * 0.14;
            const dx = Math.cos(angle);
            const dz = Math.sin(angle);
            let length = 11 + random() * 9;
            let end = { x: start.x + dx * length, z: start.z + dz * length };
            while (!sketchGeometry.withinSite(end, site, 3) && length >= 7) {
              length -= 2;
              end = { x: start.x + dx * length, z: start.z + dz * length };
            }
            if (length < 7) continue;
            const conflicts = [...inputRoads, ...branches].some(existing =>
              (existing !== road && crosses(start, end, existing)) || distanceToRoad(end, existing) < 3.7
            );
            if (!conflicts) branches.push({ ...asRoad(start, end, 2.5), parentBranchIndex });
          }
        }
        offset -= road.length;
      }
    });
    return branches;
  }

  function placeBuildings(roads, site, spacing, height, random) {
    const buildings = [];
    for (const road of roads) {
      for (let offset = 4.8; offset < road.length - 2; offset += spacing) {
        for (const side of [-1, 1]) {
          const width = 3 + random() * 1.8;
          const depth = 3.7 + random() * 2.1;
          const setback = road.width / 2 + depth / 2 + 0.85;
          const x = road.start.x + road.dx * offset - road.dz * setback * side;
          const z = road.start.z + road.dz * offset + road.dx * setback * side;
          const footprint = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([along, across]) => ({
            x: x + (along * width * road.dx - across * depth * road.dz) / 2,
            z: z + (along * width * road.dz + across * depth * road.dx) / 2,
          }));
          if (!footprint.every(point => sketchGeometry.withinSite(point, site, 0.3))) continue;
          const center = { x, z };
          const radius = Math.hypot(width, depth) / 2;
          if (roads.some(other => other !== road && distanceToRoad(center, other) < radius + other.width / 2 + 0.2)) continue;
          if (buildings.some(other => sketchGeometry.distance(center, other.center) < (other.radius + radius) * 0.87)) continue;
          buildings.push({ center, radius, footprint, height, tone: Math.floor(random() * 4) });
        }
      }
    }
    return buildings.map(({ footprint, height, tone }) => ({ footprint, height, tone }));
  }

  // Both modes supply the main road and first-level branches as fixed inputs.
  function generate({ site, primaryRoad, firstLevelBranches = [], settings }) {
    const random = seededRandom(settings.seed);
    const primary = asRoads(primaryRoad, 4);
    const firstLevel = firstLevelBranches.map(branch => asRoads(branch.points, 3.2));
    const secondLevel = growSecondLevel(primary, firstLevel, site, settings.roadDensity, random);
    const buildings = placeBuildings([...primary, ...firstLevel.flat(), ...secondLevel], site, settings.buildingSpacing, settings.buildingHeight, random);
    return {
      secondLevelBranches: secondLevel.map(({ start, end, width, parentBranchIndex }) => ({ start, end, width, parentBranchIndex })),
      buildings,
    };
  }

  return { generate };
})();
