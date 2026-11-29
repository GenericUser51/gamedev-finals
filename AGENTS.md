# Project Instructions

## Unity CLI

Use the `unity` CLI to interact with the running Unity Editor instead of editing `.unity` scene YAML manually or asking the user to click in the Inspector.

- Check connection and compile scripts: `unity status`, `unity recompile`
- Inspect/edit scenes and wire Inspector references: `unity command`
- Capture screenshots to visually inspect the game/editor (save under `Temp/` so they stay gitignored and outside `Assets/`, then read the PNG file):
  - Game view: `unity command capture game_view --output-path Temp/game_view.png`
  - Scene view: `unity command capture scene_view --output-path Temp/scene_view.png`
  - Any Editor window: `unity command capture editor_window --window <Title> --output-path Temp/window.png`
- For full usage when needed: `unity skill show`
