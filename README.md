# Royal Rush

Royal Rush is a portrait-oriented Unity endless runner targeting Android.

## Project setup

- Unity: `6000.5.5f1`
- Render pipeline: Universal Render Pipeline
- Input: Unity Input System
- Camera: Cinemachine
- Build scenes, in order: `Assets/Scenes/Menu.unity`, `Assets/Scenes/Main.unity`

Open the project with the recorded Unity version and let Unity restore packages from
`Packages/manifest.json`. Generated folders and local builds are intentionally ignored.

## Runtime structure

- `GameManager` owns run state, time, pause/resume, game over, and reward commit.
- `PlayerContoller` owns keyboard, swipe, lane, jump, and slide behavior.
- `LevelGenerator` streams and pools moving road chunks.
- `ObstacleSpawner` schedules pooled hazards independently of frame-rate settings.
- `ScoreManager` keeps run rewards transient until a completed run commits them.
- `GameSettings` exposes 30, 60, and 120 FPS targets and adaptive mobile render scale.

## Editor tools

Project-specific tools are under the **Royal Rush** Unity menu. Character menu scene
rebuilding is manual so entering Play Mode can never trigger an editor scene write.

## Android development builds

Development builds may use debug signing. Before a store release, enable the configured
release keystore and increment `AndroidBundleVersionCode`; those values are deliberately
left under manual release control.
