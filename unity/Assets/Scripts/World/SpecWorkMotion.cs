using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        // Project work is a temporary visit. Never save a station or an approach path as the home position.
        private static readonly Vector2 DeskSpot = AtelierRoom.OnFloor(new Vector2(.20f,-1.22f),AtelierRoom.Desk);
        // Stand near the front corner so the brass gear doesn't hide the buddy's face.
        private static readonly Vector2 BenchSpot = AtelierRoom.OnFloor(new Vector2(1.95f,1.08f),AtelierRoom.Chest);
        private static readonly Vector2 ShowSpot = new Vector2(-.05f,1.70f);
        private Vector2 workOrigin, workOrbit;
        private float workHeading, workZoom;
        private string workZone, workResult;
        private bool workPaid;
        private VillageRole? returnFarewell;
        private Action returnAction;
        private SpecWorkProps workProps;
        internal string WorkPose { get; private set; } = "";
        internal float WorkSeconds { get; private set; }
        internal bool WorkWalkable { get; private set; }
        internal bool WorkArrived => WorkPose.Length > 0 && route.Count == 0;
        private bool Presenting => WorkPose == "spec_ready" || WorkPose == "execution_done";
        internal bool SpecPresented => WorkPose.Length == 0 || (Presenting && WorkSeconds > 1.55f);

        internal void BeginSpecWork(string phase)
        {
            if (!pet || desktop || !activityPaused || evolution != null) return;
            if (WorkPose.Length == 0)
            {
                StopWalking();
                workZone = Zone;
                workOrigin = location;
                workHeading = pet.Animator.FacingYaw;
                workOrbit = orbitTarget;
                workZoom = zoom;
                returnFarewell = pendingFarewell;
                returnAction = afterFarewell;
                WorkPose = phase;
                if (Zone != "room") Enter("room",roomPaths.Spawn,false);
                workProps = new SpecWorkProps(transform,markerPaint);
            }
            workPaid = false;
            workResult = null;
            SetWorkStation(phase);
        }

        internal void PresentSpecWhenReady(string phase, bool paid)
        {
            workResult = phase;
            workPaid = paid;
        }

        private void SetWorkStation(string phase)
        {
            WorkPose = phase;
            WorkSeconds = 0;
            WorkWalkable = Paths.Walkable(location);
            pet.Animator.LeaveTable();
            effects.Clear();
            route.Clear();
            Vector2 target = Presenting ? ShowSpot : phase == "generating_spec" ? DeskSpot : BenchSpot;
            var path = StationRoute(Paths,location,target);
            if (path != null) route.AddRange(path);
            workProps.Stage(phase);
        }

        internal static List<Vector2> StationRoute(HideoutPaths paths, Vector2 start, Vector2 target)
        {
            // Housing placements can hide a preferred stand point. Approach the closest reachable edge.
            var path = paths.Route(start,target);
            for (int ring = 1; path == null && ring <= 6; ring++)
            {
                for (int i = 0; path == null && i < 8; i++)
                {
                    float angle = Mathf.PI*.25f*i;
                    path = paths.Route(start,target+new Vector2(-Mathf.Cos(angle),Mathf.Sin(angle))*(.32f*ring));
                }
            }
            return path;
        }

        internal void StepSpecWork(float dt)
        {
            if (SpecPresented) return;
            if (!Presenting && workResult != null && WorkSeconds > 1.4f)
                SetWorkStation(workResult);

            bool building = WorkPose == "executing_spec";
            Vector3 velocity = Vector3.zero;
            if (route.Count > 0)
            {
                var previous = location;
                var direction = route[0]-location;
                float wanted = -Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg;
                float turn = Mathf.DeltaAngle(pet.Animator.FacingYaw,wanted);
                float speed = Mathf.Clamp(pet.Speed*1.35f,2.6f,4f)*Mathf.Max(.18f,Mathf.Cos(turn*Mathf.Deg2Rad));
                location = Vector2.MoveTowards(location,route[0],speed*dt);
                WorkWalkable &= Paths.Visible(previous,location);
                if (dt > 0) velocity = Place((location-previous)/dt,0);
                PlacePet();
                if ((route[0]-location).sqrMagnitude < .000001f) route.RemoveAt(0);
            }
            else
            {
                if (Presenting)
                {
                    if (WorkSeconds == 0)
                    {
                        pet.Animator.PlayHappyBounce();
                        pet.Segments.Greet();
                        for (int i=-1; i<=1; i++)
                            effects.Emit(workPaid ? PetCareEffects.Symbol.Coin : PetCareEffects.Symbol.Star,
                                BubbleAnchorPosition,view,i*.35f,(i+1)*.13f);
                    }
                    pet.Animator.Face(-view.transform.forward,dt);
                }
                else
                {
                    var toward = workProps.Focus-pet.transform.localPosition;
                    pet.Animator.Face(toward-view.transform.forward*(building ? .35f : .26f),dt);
                    var stroke = workProps.MoveTool(WorkSeconds + dt);
                    var eyes = pet.transform.localPosition + Vector3.up * (pet.FaceHeight + pet.Animator.HeightAboveGround);
                    pet.Animator.WorkAtTable(building, WorkSeconds + dt, stroke, eyes, toward);
                    if (building && SpecWorkProps.Clicked(WorkSeconds, WorkSeconds + dt))
                        effects.Emit(PetCareEffects.Symbol.Spark,transform.TransformPoint(stroke.Target),view);
                }
                WorkSeconds += dt;
            }
            float lastStride = pet.Animator.StridePhase;
            pet.Pose(dt,velocity);
            if (!pet.Hovers && pet.Animator.StridePhase < lastStride && velocity.sqrMagnitude > .001f)
                AtelierAudio.Current?.Footstep(Paths.FootstepSurface(location));
            CameraPose();
            if (Presenting)
                workProps.Present(WorkSeconds, pet.transform.localPosition, pet.BodyHeight, pet.Animator.HeightAboveGround,
                    view.transform.forward);
            effects.Step(dt,view);
        }

        private void FrameSpecWork(ref Vector3 focus, ref float size, ref float turn, ref float lift)
        {
            float close = Mathf.SmoothStep(0,1,WorkSeconds*1.8f);
            var face = pet.transform.localPosition + Vector3.up * (pet.BodyHeight*.52f+.08f);
            focus = Presenting ? face : Vector3.Lerp(face,workProps.Surface,.40f*close);
            float framing = Mathf.Max(Presenting ? 1.54f : 1.8f,pet.BodyHeight*.74f+.56f);
            size = Mathf.Max(Mathf.Lerp(2.8f,framing,close),1.48f/Mathf.Max(.25f,view.aspect));
            float angle = Presenting ? 14f : WorkPose == "generating_spec" ? 66f : 26f;
            turn = Mathf.DeltaAngle(yaw*Mathf.Rad2Deg,angle);
            lift = (Presenting ? .32f : .42f)-elevation;
        }

        internal void EndSpecWork()
        {
            if (WorkPose.Length == 0) return;
            workProps?.Dispose();
            workProps = null;
            effects.Clear();
            route.Clear();
            if (Zone != workZone) Enter(workZone,workOrigin,false);
            else { location = workOrigin; PlacePet(); }
            pendingFarewell = returnFarewell;
            afterFarewell = returnAction;
            returnAction = null;
            dirty = false;
            WorkPose = "";
            WorkSeconds = 0;
            pet.Animator.ResetFacing(workHeading);
            pet.Pose(0, Vector3.zero);
            orbitTarget = workOrbit;
            yaw = workOrbit.x;
            elevation = workOrbit.y;
            zoom = workZoom;
            hasCameraPose = false;
            CameraPose();
        }
    }
}
