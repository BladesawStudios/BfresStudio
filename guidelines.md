# Guidelines

## Size

- Classes are about 256 lines at most.
- Methods are about 64 lines at most.
- A file longer than that is split by what its parts are, not by where the line fell: each part is a class that can be named.

## Comments

- Every class has a `<summary>` and a `<remarks>`, and nothing else is an XML doc comment: no `<param>`, `<returns>` or member docs.
- The `<summary>` is 1-2 sentences that say what the class is.
- The `<remarks>` says in more detail what the class does: what it holds, what it guarantees, what a reader needs to know before using it.
- Remarks describe the class as it is. They never refer to how it used to work, what it replaced, or what is planned.
- Every other comment is a regular `//` comment of 1-2 sentences, and only where the code cannot say it.
- No giant comments, no comments on every member, no history.

## Code

- No re-defining shared code. Behavior that more than one class needs (reading a table, formatting a value, drawing a control) is one class that the others call.
- No ad-hoc copies. A second definition that works slightly differently "for convenience" is a bug in the design: extend the shared class instead.
- Always abstract the shared part.
- Nothing is temporary: no stopgaps, no "for now".
- `// TODO:` is for work that genuinely has to wait. It says what the code does today and what would remove the limitation. Keep them sparse.
- A stopgap that prevents a partial implementation is the one allowed workaround. It is marked `// TODO:` and says it exists to prevent a partial implementation.

## Projects

- Dependencies point down: `Core`, then `Rendering`, then `UI`, then `App`. A project never references one above it. `Import` sits beside `Rendering`: it references `Core` only, and `App` references it. `Shaded` sits there too: it references `Core`, Owl (the Switch 2 game) and `Shaded.King`; Owl, the game renderer, draws the model with the game's shaders, and keeps the prepared game data in the user's application folder.
- `Core` holds state and math and knows no GL, no ImGui and no windowing.
- Only `Rendering` calls GL. `UI` asks it for what is on the card; `App` creates the context and hands it over.
- Only `UI` calls ImGui. Windowing, input devices and the operating system belong to `App`.
- Format libraries (BfresSharp and what it reads) are referenced only by `Import`, which turns a file into plain `Core` data, and not by `Core`, `Rendering` or `UI`.
- `Shaded.King` draws Tears of the Kingdom and Breath of the Wild with KingRenderingSharp and holds what both renderers share: the render threads and the base of a view. `Shaded` routes each file to Owl or King by its romfs. Each draws on a thread with its own GL context, which `App` makes, and hands finished pictures to the window as shared textures. The model preparers are processes of their own, built beside the app.
- Owl and the game's own files are referenced only by `Shaded` and `Shaded.King`. Nothing from a game is written into the repository or shipped.
- A new project is added in the same commit as the first thing that belongs in it, and an empty project is not created.

## Interface

- The look follows Blender's dark theme, darker: flat areas with thin gaps, headers, collapsible panels and a status bar. It does not look like a stock ImGui tool.
- Areas are placed by the shell, not floated: no title bars, no movable windows, no `imgui.ini`.
- A window over the interface (the preferences, a question, a picker) is a `Dialog`: a title bar to drag it by, a close button, edges to resize it by.
- Text is short. A control whose label says what it does has none; one that needs more has a one-sentence tooltip; text is on screen only for a warning or a consequence, in one line.
- Text is a plain system sans (Segoe UI on Windows, DejaVu Sans elsewhere) and a system monospace for numbers. No decorative or icon-style fonts, and no bitmap default font when a system face exists.
- Every colour, size and spacing comes from `Theme`. A panel never hard-codes one.
- Panels read state from `StudioState` and hold none of their own beyond what is on screen (a scroll position, an open popup).
- A control that does nothing is not shown.

## Errors

- An exception is either handled (the user is told, and the cause is logged) or allowed to propagate.
- An empty `catch` is allowed only for a best-effort operation, narrows to the exception types it expects, and says what is lost.
- A GL error names the pass and the resource.

## Platforms

- BfresStudio builds for `win-x64` and `linux-x64`. A call into the operating system is guarded by `OperatingSystem.Is...` and has an answer for the other platform, even if the answer is "not available".
- Paths inside a game's files use `/`.
- Anything the window library already does for every platform goes through it, not a native call.

## Process

- One system per branch, and one commit per class or per concern.
- A refactor changes no behavior. If behavior has to change, it is its own commit and says so.
- The build passes before a branch is merged.
- Commits are authored by the person doing the work, with no co-author trailers.
