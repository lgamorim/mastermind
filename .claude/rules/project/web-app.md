---
paths:
  - "src/Mastermind.WebApp/**"
  - "test/Mastermind.WebApp.UnitTests/**"
---
# Web app rules

- `Mastermind.WebApp` is a standalone Blazor WebAssembly app, not the Blazor
  Web App `overlays/frontend-blazor.md` is written for: there is no server,
  every component runs in the browser, and nothing is prerendered. So these
  parts of the overlay have nothing to act on here: choosing a render mode
  (there is no `@rendermode`), the server/HTTP-client split, Interactive
  Server circuits and their DI lifetimes (Scoped is effectively a singleton,
  as the overlay says for WebAssembly), prerendering and
  `PersistentComponentState`, static-SSR forms (`[SupplyParameterFromForm]`,
  antiforgery), and server-side enforcement (the whole game runs in the
  player's browser). The rest applies as written.
- The browser JavaScript is a test boundary, as that overlay allows: the theme
  (`theme.js`), saved games and stats (`storage.js`), the help dialog
  (`dialog.js`), Firefox's drag payload (`drag-compat.js`) and the clipboard
  call behind the Daily share button. bUnit tests cover each JS interop call
  from the C# side (`drag-compat.js` has none: the page loads it directly);
  the scripts themselves are checked by hand in the running app, in Firefox
  too for the drag, and get no browser tests.
