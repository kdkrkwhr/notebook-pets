import * as THREE from 'three';

const joints = ['body','crest','tail','armL','armR','legFL','legFR','legBL','legBR'];
const gaits = ['biped','quadruped','hover'];
const shapes = ['oval','box','cone','leaf','drop','stroke'];
const rigNames = new Set(joints);
const radians = THREE.MathUtils.degToRad;

function vector(value, limit, positive = false) {
  return Array.isArray(value) && value.length === 3 && value.every(
    n => Number.isFinite(n) && Math.abs(n) <= limit && (!positive || n > 0)
  );
}

export function validateRecipe(recipe) {
  if (!gaits.includes(recipe?.gait) || !Array.isArray(recipe.parts) ||
      recipe.parts.length < 1 || recipe.parts.length > 60) throw Error('Invalid recipe or gait');
  for (const part of recipe.parts) {
    if (!rigNames.has(part.joint) || !shapes.includes(part.shape) || !/^#[0-9a-f]{6}$/i.test(part.color)) {
      throw Error('Invalid material, shape or joint: ' + part.name);
    }
    if (part.shape === 'stroke') {
      if (!Array.isArray(part.points) || part.points.length < 2 || part.points.length > 12 ||
          !part.points.every(p => vector(p, 5)) || !(part.radius > 0 && part.radius <= 1)) {
        throw Error('Invalid stroke: ' + part.name);
      }
    } else if (!vector(part.p, 5) || !vector(part.s, 5, true) || !vector(part.r ?? [0,0,0], 360)) {
      throw Error('Invalid solid: ' + part.name);
    }
  }
}

function geometryFor(part) {
  if (part.shape === 'stroke') {
    const curve = new THREE.CatmullRomCurve3(part.points.map(p => new THREE.Vector3(...p)));
    return new THREE.TubeGeometry(curve, part.points.length * 4, part.radius, 8, false);
  }
  if (part.shape === 'box') return new THREE.BoxGeometry(1, 1, 1);
  if (part.shape === 'cone') return new THREE.ConeGeometry(0.5, 1, 24);
  if (part.shape === 'oval') return new THREE.SphereGeometry(0.5, 32, 20);
  const profile = [];
  for (let i = 0; i <= 24; i++) {
    const t = i / 24;
    const radius = part.shape === 'leaf' ? 0.5 * Math.sin(Math.PI*t)
      : 0.5 * Math.sin(Math.PI*Math.pow(t, 0.66));
    profile.push(new THREE.Vector2(radius, t - 0.5));
  }
  return new THREE.LatheGeometry(profile, 24);
}

// Keep one measured support point on each paw fixed in world space during stance.
function supportPoint(group) {
  group.updateWorldMatrix(true,true);
  const point = new THREE.Vector3();
  const lowest = new THREE.Vector3(0,Infinity,0);
  for (const mesh of group.children) {
    const positions = mesh.geometry.attributes.position;
    for (let i = 0; i < positions.count; i++) {
      point.fromBufferAttribute(positions,i).applyMatrix4(mesh.matrixWorld);
      if (point.y < lowest.y) lowest.copy(point);
    }
  }
  return lowest;
}

function makeClip(gait, active, groups, feet, stride) {
  const length = gait === 'hover' ? 1.8 : active ? 0.84 : 2.6;
  const tracks = [];
  const steps = 48;
  const times = Array.from({length:steps+1}, (_, i) => length * i / steps);
  const bob = times.flatMap(t => {
    const phase = 2*Math.PI*t/length;
    const height = gait === 'hover' ? (1-Math.cos(phase))*0.045
      : active ? (1-Math.cos(2*phase))*0.016 : 0;
    return [0,height,0];
  });
  tracks.push(new THREE.VectorKeyframeTrack('Motion.position', times, bob));
  for (const group of groups) {
    const joint = group.name;
    const leg = joint.startsWith('leg'), arm = joint.startsWith('arm');
    const side = joint.endsWith('L') ? -1 : 1;
    const diagonal = joint.includes('B') ? -side : side;
    const rotations = times.flatMap(t => {
      const phase = 2*Math.PI*t/length;
      const wave = Math.sin(phase);
      let pitch = 0, roll = 0;
      if (active && leg) pitch = 0.42 * diagonal * wave;
      if (arm) pitch = (active ? -0.20 : -0.035) * side * wave;
      if (joint === 'crest') roll = (active ? 0.085 : 0.035)*Math.sin(phase-0.7);
      if (joint === 'tail') roll = (active ? 0.13 : 0.065)*Math.sin(phase-0.4);
      if (gait === 'hover' && joint === 'body') roll = 0.025 * wave;
      return new THREE.Quaternion().setFromEuler(new THREE.Euler(pitch,0,roll)).toArray();
    });
    tracks.push(new THREE.QuaternionKeyframeTrack(joint+'.quaternion', times, rotations));
    if (leg) {
      const foot = feet.get(joint);
      const offset = foot.clone().sub(group.position);
      const positions = times.flatMap((t,i) => {
        if (!active) return group.position.toArray();
        const u = (t/length + (diagonal < 0 ? 0.5 : 0)) % 1;
        const swing = Math.max(0,2*u-1);
        const smooth = swing*swing*(3-2*swing);
        const travel = stride*(0.25-u+smooth);
        const lift = Math.min(0.13,stride*0.19)*Math.sin(Math.PI*swing)**2;
        const rotated = offset.clone().applyQuaternion(new THREE.Quaternion().fromArray(rotations,i*4));
        return [foot.x-rotated.x, lift-bob[i*3+1]-rotated.y, foot.z+travel-rotated.z];
      });
      tracks.push(new THREE.VectorKeyframeTrack(joint+'.position',times,positions));
    }
  }
  return new THREE.AnimationClip(active ? 'Move' : 'Idle', length, tracks);
}

export function makeBuddy(recipe) {
  validateRecipe(recipe);
  const root = new THREE.Group();
  root.name = 'Buddy';
  const motion = new THREE.Group();
  motion.name = 'Motion';
  root.add(motion);
  const groups = new Map(), materials = new Map(), solids = new Map();
  for (const [i,part] of recipe.parts.entries()) {
    let group = groups.get(part.joint);
    if (!group) {
      group = new THREE.Group();
      group.name = part.joint;
      groups.set(part.joint,group);
      motion.add(group);
    }
    if (!materials.has(part.color)) materials.set(part.color, new THREE.MeshStandardMaterial({
      color: part.color, roughness: 0.83, metalness: 0
    }));
    let geometry;
    if (part.shape === 'stroke') geometry = geometryFor(part);
    else {
      if (!solids.has(part.shape)) solids.set(part.shape,geometryFor(part));
      geometry = solids.get(part.shape);
    }
    const mesh = new THREE.Mesh(geometry,materials.get(part.color));
    mesh.name = 'part_'+i;
    mesh.userData.label = String(part.name ?? '').slice(0,80);
    if (part.shape !== 'stroke') {
      mesh.position.fromArray(part.p);
      mesh.scale.fromArray(part.s);
      mesh.rotation.set(...(part.r ?? [0,0,0]).map(radians));
    }
    mesh.castShadow = true;
    group.add(mesh);
  }
  // Pivot limbs at their attachment, in model space. Keep the authored rest pose.
  for (const [name, group] of groups) {
    const box = new THREE.Box3().setFromObject(group,true);
    const pivot = box.getCenter(new THREE.Vector3());
    if (name.startsWith('leg') || name.startsWith('arm')) pivot.y = box.max.y;
    if (name === 'crest') pivot.y = box.min.y;
    group.position.copy(pivot);
    for (const mesh of group.children) mesh.position.sub(pivot);
  }
  const feet = new Map([...groups].filter(([name])=>name.startsWith('leg')).map(([name,group])=>[name,supportPoint(group)]));
  const shortest = Math.min(...[...feet].map(([name,point])=>groups.get(name).position.y-point.y));
  const stride = THREE.MathUtils.clamp(1.5*shortest,0.34,1.0);
  const clips = [false,true].map(active => makeClip(recipe.gait,active,groups.values(),feet,stride));
  const speed = feet.size ? stride/clips[1].duration : 1.6;
  return {root,clips,speed};
}
