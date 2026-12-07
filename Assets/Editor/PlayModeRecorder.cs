using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.Toolbars;
using UnityEngine;

namespace GARA.EditorTools
{
    // One-click 1080p MP4 capture of the Game view during play mode.
    [InitializeOnLoad]
    public static class PlayModeRecorder
    {
        private const string ToolbarPath = "Play Mode Recorder";
        private const string FolderToolbarPath = "Open Recordings Folder";
        private const string PendingStartKey = "PlayModeRecorder.PendingStart";
        private const int Width = 1920;
        private const int Height = 1080;
        private const float FrameRate = 60f;

        private static RecorderController _controller;
        private static string _lastOutputPath;

        static PlayModeRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static string RecordingsFolder =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "Recordings");

        public static bool IsRecording => _controller != null && _controller.IsRecording();

        [MenuItem("Tools/Record Play Mode (1080p) %&r")]
        public static void Toggle()
        {
            if (IsRecording)
            {
                Stop();
            }
            else if (EditorApplication.isPlaying)
            {
                Start();
            }
            else
            {
                // Enter play mode first; recording starts once it is running.
                SessionState.SetBool(PendingStartKey, true);
                EditorApplication.isPlaying = true;
            }
        }

        [MainToolbarElement(ToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle)]
        private static MainToolbarElement CreateToolbarButton()
        {
            var icon = EditorGUIUtility.IconContent(IsRecording ? "Record On" : "Record Off").image as Texture2D;
            var content = new MainToolbarContent(icon, IsRecording ? "Stop recording" : "Record play mode at 1080p (Ctrl+Alt+R)");
            return new MainToolbarButton(content, Toggle);
        }

        [MenuItem("Tools/Open Recordings Folder %&#r")]
        public static void OpenFolder()
        {
            Directory.CreateDirectory(RecordingsFolder);
            EditorUtility.OpenWithDefaultApp(RecordingsFolder);
        }

        [MainToolbarElement(FolderToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle)]
        private static MainToolbarElement CreateFolderToolbarButton()
        {
            var icon = EditorGUIUtility.IconContent("FolderOpened Icon").image as Texture2D;
            var content = new MainToolbarContent(icon, "Open recordings folder (Ctrl+Alt+Shift+R)");
            return new MainToolbarButton(content, OpenFolder);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingStartKey, false))
            {
                SessionState.SetBool(PendingStartKey, false);
                Start();
            }
            else if (change == PlayModeStateChange.ExitingPlayMode && IsRecording)
            {
                Stop();
            }
        }

        private static void Start()
        {
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Play Mode Movie";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = Width,
                OutputHeight = Height
            };

            Directory.CreateDirectory(RecordingsFolder);
            _lastOutputPath = Path.Combine(RecordingsFolder,$"PlayMode_{DateTime.Now:yyyyMMdd_HHmmss}");
            movie.OutputFile = _lastOutputPath;

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = FrameRate;
            settings.CapFrameRate = true;

            _controller = new RecorderController(settings);
            _controller.PrepareRecording();
            if (!_controller.StartRecording())
            {
                Debug.LogError("[PlayModeRecorder] Failed to start recording.");
                _controller = null;
            }
            else
            {
                Debug.Log($"[PlayModeRecorder] Recording {Width}x{Height} → {_lastOutputPath}.mp4");
            }

            MainToolbar.Refresh(ToolbarPath);
        }

        private static void Stop()
        {
            _controller.StopRecording();
            _controller = null;
            Debug.Log($"[PlayModeRecorder] Saved {_lastOutputPath}.mp4");
            MainToolbar.Refresh(ToolbarPath);
        }
    }
}
