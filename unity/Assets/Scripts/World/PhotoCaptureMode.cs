using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        private readonly List<Canvas> photoCanvases = new List<Canvas>();
        private PetSpeechBubbleUI photoBubble;
        private Vector3 previousCameraPosition;
        private Quaternion previousCameraRotation;
        private float previousCameraSize, photoSize, photoSizeVelocity, shutterTime;
        private Vector3 photoAngles, photoTarget, photoVelocity;
        private bool capturing, shutterPending;
        internal float PhotoRoll => photoAngles.z;
        internal float ShutterFlash => !PhotoActive ? 0f : shutterPending ? 1f :
            1f - Mathf.SmoothStep(0, 1, (Time.unscaledTime - shutterTime) / .19f);
        private Vector2 previousPhotoPointer;
        private bool photoDragging, photoMarkerVisible, photoEffectsVisible;
        private bool photoOpenedFromSettings;

        internal bool PhotoActive { get; private set; }
        internal int PhotoExitFrame { get; private set; } = -1;
        internal Func<bool, bool> CanUsePhotoControls { private get; set; }
        internal Vector3 PhotoFocusPoint => pet ? pet.VisibleBounds().center : transform.position;
        internal bool CanEnterPhotoModeFromSettings => !PhotoActive && PhotoAvailable(true);
        internal string LastPhotoMessage { get; private set; }

        private bool PhotoAvailable(bool fromSettings) =>
            isActiveAndEnabled && view && view.isActiveAndEnabled && pet &&
            (Zone == "yard" || Zone == "room") && !desktop && !ActivityBlocked &&
            !HousingEditing && !InteractionBusy && !VillageConversationBusy && !entering &&
            !(manualController && manualController.enabled) &&
            (CanUsePhotoControls?.Invoke(fromSettings) ?? CanUseMovementKeys?.Invoke() ?? true);

        internal bool TryEnterPhotoMode() => BeginPhoto(false);
        internal bool TryEnterPhotoModeFromSettings() => BeginPhoto(true);

        internal bool HandlePhotoKey(KeyCode key)
        {
            if (!PhotoActive) return key == KeyCode.H && TryEnterPhotoMode();
            if (key != KeyCode.H && key != KeyCode.Escape) return false;
            ExitPhotoMode();
            return true;
        }

        private bool BeginPhoto(bool fromSettings)
        {
            if (PhotoActive || !PhotoAvailable(fromSettings)) return false;
            StopRoutine();
            PhotoActive = true;
            photoOpenedFromSettings = fromSettings;
            previousCameraPosition = view.transform.position;
            previousCameraRotation = view.transform.rotation;
            previousCameraSize = view.orthographicSize;
            Vector3 offset = -view.transform.forward;
            photoTarget = photoAngles = new Vector3(Mathf.Atan2(offset.x, -offset.z),
                Mathf.Asin(Mathf.Clamp(offset.y, -1f, 1f)), 0);
            photoVelocity = Vector3.zero;
            photoSizeVelocity = 0;
            shutterPending = false;
            shutterTime = -1f;
            touch.Clear();

            // Keep inactive prompts and paused bubble pages in their original states.
            photoBubble = GetComponent<PetSpeechBubbleUI>();
            if (photoBubble) photoBubble.SetPhotoHidden(true);
            foreach (var canvas in GetComponentsInChildren<Canvas>(true))
            {
                if (!canvas.enabled) continue;
                photoCanvases.Add(canvas);
                canvas.enabled = false;
            }
            photoMarkerVisible = marker && marker.activeSelf;
            photoEffectsVisible = effects && effects.gameObject.activeSelf;
            if (photoMarkerVisible) marker.SetActive(false);
            if (photoEffectsVisible) effects.gameObject.SetActive(false);
            photoSize = view.orthographicSize = Mathf.Min(previousCameraSize, Mathf.Max(2.4f, pet.BodyHeight * 1.65f));
            FramePhoto();
            return true;
        }

        private bool UpdatePhotoCapture()
        {
            bool focused = Application.isFocused;
            if (focused && Input.GetKeyDown(KeyCode.H) && HandlePhotoKey(KeyCode.H)) return true;
            if (!PhotoActive) return false;
            // PNG encoding can take longer than the flash. Start its clock on the next visible frame.
            if (shutterPending)
            {
                shutterPending = false;
                shutterTime = Time.unscaledTime;
            }
            if (focused && Input.GetKeyDown(KeyCode.Escape)) return HandlePhotoKey(KeyCode.Escape);
            if (!PhotoAvailable(photoOpenedFromSettings))
            {
                ExitPhotoMode();
                return true;
            }
            if (!focused || !Input.GetMouseButton(0)) photoDragging = false;
            if (focused)
            {
                Vector2 pointer = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) { photoDragging = true; previousPhotoPointer = pointer; }
                float roll = (Input.GetKey(KeyCode.Q) ? 1f : 0f) - (Input.GetKey(KeyCode.E) ? 1f : 0f);
                AdjustPhotoCamera(photoDragging ? pointer - previousPhotoPointer : Vector2.zero,
                    Input.mouseScrollDelta.y, roll * 34f * Mathf.Min(Time.unscaledDeltaTime, .1f));
                if (Input.GetKeyDown(KeyCode.R)) photoTarget.z = 0;
                previousPhotoPointer = pointer;
                if (Input.GetKeyDown(KeyCode.F9)) StartCoroutine(SavePhotoFrame());
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .12f);
            pet.Pose(dt, Vector3.zero);
            if (dt > 0f)
            {
                photoAngles = Vector3.SmoothDamp(photoAngles, photoTarget, ref photoVelocity, .115f, Mathf.Infinity, dt);
                view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, photoSize, ref photoSizeVelocity, .14f, 32f, dt);
            }
            FramePhoto();
            return true;
        }

        internal void AdjustPhotoCamera(Vector2 drag, float scroll, float roll = 0)
        {
            if (!PhotoActive) return;
            photoTarget.x -= drag.x * .006f;
            photoTarget.y = Mathf.Clamp(photoTarget.y - drag.y * .004f, .16f, 1.3f);
            photoTarget.z = Mathf.Clamp(photoTarget.z + roll, -28f, 28f);
            photoSize = Mathf.Clamp(photoSize * Mathf.Exp(-scroll * .15f), .85f, 12f);
        }

        private void FramePhoto()
        {
            var aim = PhotoFocusPoint;
            float slope = Mathf.Cos(photoAngles.y);
            var offset = new Vector3(Mathf.Sin(photoAngles.x) * slope, Mathf.Sin(photoAngles.y), -Mathf.Cos(photoAngles.x) * slope);
            view.transform.SetPositionAndRotation(aim + offset * HomeCameraDistance,
                Quaternion.LookRotation(-offset) * Quaternion.AngleAxis(photoAngles.z, Vector3.forward));
            visuals?.SetPhotoFocus(true, aim);
        }

        internal void ExitPhotoMode()
        {
            if (!PhotoActive) return;
            PhotoActive = photoDragging = capturing = false;
            PhotoExitFrame = Time.frameCount;
            visuals?.SetPhotoFocus(false, default);
            if (view)
            {
                view.transform.SetPositionAndRotation(previousCameraPosition, previousCameraRotation);
                view.orthographicSize = previousCameraSize;
            }
            foreach (var canvas in photoCanvases)
                if (canvas) canvas.enabled = true;
            photoCanvases.Clear();
            if (photoMarkerVisible && marker) marker.SetActive(true);
            if (photoEffectsVisible && effects) effects.gameObject.SetActive(true);
            if (photoBubble) photoBubble.SetPhotoHidden(false);
            photoBubble = null;
        }

        internal const int DiaryWidth = 320, DiaryHeight = 180;
        internal const float DiaryAspect = (float)DiaryWidth / DiaryHeight;
        internal event Action<string> PhotoForDiary;

        // Read only this camera's URP output (or the existing F9 game frame). No screen or desktop capture.
        internal string DiaryThumbnail(Texture source = null)
        {
            if (!view || desktop || !view.isActiveAndEnabled) return null;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(DiaryWidth,DiaryHeight,24,RenderTextureFormat.ARGB32);
            Texture2D small = null;
            try
            {
                if (source)
                {
                    float ratio = source.width / (float)source.height / DiaryAspect;
                    var crop = new Vector2(Mathf.Min(1,1/ratio),Mathf.Min(1,ratio));
                    Graphics.Blit(source,target,crop,(Vector2.one-crop)*.5f);
                }
                else
                {
                    var request = new RenderPipeline.StandardRequest {destination = target};
                    RenderPipeline.SubmitRenderRequest(view,request);
                }
                RenderTexture.active = target;
                small = new Texture2D(DiaryWidth,DiaryHeight,TextureFormat.RGB24,false);
                small.ReadPixels(new Rect(0,0,DiaryWidth,DiaryHeight),0,0,false);
                small.Apply(false);
                byte[] jpeg = small.EncodeToJPG(76);
                if (jpeg.Length > 33750) jpeg = small.EncodeToJPG(52);
                return jpeg.Length > 33750 ? null : Convert.ToBase64String(jpeg);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Diary thumbnail unavailable · "+ex.Message);
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (small) Destroy(small);
            }
        }

        internal IEnumerator SavePhotoFrame(string file = null, bool attachToDiary = false)
        {
            // Never photograph our own feedback, including on repeated F9 presses.
            if (!PhotoActive || !view || capturing || ShutterFlash > 0) yield break;
            attachToDiary |= file == null;
            capturing = true;
            yield return new WaitForEndOfFrame();
            capturing = false;
            if (!PhotoActive || !view) yield break;
            Texture2D frame = null;
            var previousTarget = RenderTexture.active;
            try
            {
                RenderTexture.active = null;
                frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                frame.Apply(false, false);
                if (file == null)
                {
                    string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                    string folder = Path.Combine(string.IsNullOrEmpty(pictures) ? Application.persistentDataPath : pictures, "NoteBuddy Atelier");
                    Directory.CreateDirectory(folder);
                    file = Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fffffff",
                        System.Globalization.CultureInfo.InvariantCulture) + ".png");
                }
                File.WriteAllBytes(file, frame.EncodeToPNG());
                shutterPending = true;
                AtelierAudio.Current?.Shutter();
                LastPhotoMessage = GameLanguage.Text("사진 저장 완료", "Photo saved") + " · " + file;
                Debug.Log(LastPhotoMessage);
                if (attachToDiary) PhotoForDiary?.Invoke(DiaryThumbnail(frame));
            }
            catch (Exception ex)
            {
                LastPhotoMessage = GameLanguage.Text("사진 저장 실패", "Could not save photo") + " · " + ex.Message;
                Debug.LogWarning(LastPhotoMessage);
            }
            finally
            {
                RenderTexture.active = previousTarget;
                if (frame) Destroy(frame);
            }
        }
    }
}
