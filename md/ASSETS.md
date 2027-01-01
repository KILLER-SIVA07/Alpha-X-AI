# Desk interface sources

The existing Desk interface uses GitHub Primer's published [NavList](https://primer.style/product/components/nav-list/), [Button](https://primer.style/product/components/button/) and [ActionList](https://primer.style/product/components/action-list/) patterns as visual references. No Primer package, font, stylesheet or runtime is loaded. Text uses Windows Segoe UI or the device's sans-serif fallback.

## Feather icons

Copyright (c) 2013-2023 Cole Bemis. Distributed under the [MIT license](../frontend/assets/feather/LICENSE). Keep the full notice with all copies.

The original SVG files in [assets/feather](../frontend/assets/feather/) come from [Feather v4.29.2](https://github.com/feathericons/feather/tree/v4.29.2/icons). The [upstream license](https://github.com/feathericons/feather/blob/v4.29.2/LICENSE) is included unchanged.

| Location | Original SVG names |
|---|---|
| Desk and navigation | sidebar, message-square, inbox, book-open, edit, calendar |
| Automation and activity | pause, play, clock |
| Composer and shortcuts | mic, paperclip, arrow-up, search, inbox, book-open |
| Important events | star |

The page embeds the source SVG markup directly in index.html. Only CSS classes, aria-hidden and focusable attributes were added to the root elements. CSS handles display size and color. Text supplies the control names. No external icon requests, image generators or new dependencies are required. Keep the embedded copies and original artwork in sync.

