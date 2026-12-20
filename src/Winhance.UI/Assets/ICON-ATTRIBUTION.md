# Icon attribution & licenses

Single source of truth for the provenance and licensing of the image assets under
`Assets/`. Entries are organized by **provenance** (where the art came from), not by
folder. When you add a new icon — in `ModeIcons/`, a future `FeatureIcons/`, anywhere —
add an entry here. Do **not** create per-folder `LICENSE.txt` files.

These asset licenses are independent of the Winhance source-code license (PolyForm
Shield 1.0.0, see the repository-root `LICENSE.txt`).

---

## Memory logo

Marco du Plessis supplied the Memory logo in `AppIcons/memory.png` for the personal configuration option.

## OpenMoji-derived art — CC BY-SA 4.0

The Winhance rocket is a derivative work based on a rocket emoji by **OpenMoji**
(<https://openmoji.org/>), licensed under the Creative Commons Attribution-ShareAlike
4.0 International License (**CC BY-SA 4.0**, <https://creativecommons.org/licenses/by-sa/4.0/>).
Modifications: redrawn/recoloured and exported to `.ico`/`.png`. Per the ShareAlike
term, every asset below — and any future asset that embeds the rocket — is also
licensed under CC BY-SA 4.0, with attribution to OpenMoji.

Files:
- `AppIcons/winhance-rocket.ico` — the application icon
- `AppIcons/winhance-rocket.png`
- `AppIcons/winhance-rocket-black-transparent-bg.png`
- `AppIcons/winhance-rocket-white-transparent-bg.png`
- `AppIcons/winhance-rocket-card.png` - the same rocket resampled to 48px for setting cards
- `ModeIcons/winhance-monitor.png` — Normal mode. Original monitor glyph by Marco du Plessis,
  displaying the rocket on its screen. Because it incorporates the OpenMoji-derived rocket, the
  **combined icon is licensed CC BY-SA 4.0**, with attribution to OpenMoji for the rocket element.

**Attribution line (use when redistributing any of the above):**
> "Rocket" by OpenMoji (<https://openmoji.org/>), licensed under CC BY-SA 4.0
> (<https://creativecommons.org/licenses/by-sa/4.0/>); modified by Marco du Plessis.

---

## Original work — © Marco du Plessis, all rights reserved

Icons drawn for Winhance that contain no third-party art. All rights reserved; not
covered by the CC BY-SA term above.

- `ModeIcons/winhance-document-search.png` — Config Review mode. Original document +
  magnifying-glass glyph by Marco du Plessis. Contains no third-party art (the rocket was removed).
- `ModeIcons/winhance-document-build.png` — Builder mode. Original document + hammer glyph by
  Marco du Plessis. Contains no third-party art (the rocket was removed).

> Any rocket-free original icon added later (e.g. under `FeatureIcons/`) belongs in this
> section. Only icons that embed the OpenMoji rocket fall under CC BY-SA.

---

## Fluent UI System Icons — MIT

Two pill icons are path geometries taken from Microsoft's **Fluent UI System Icons**
(<https://github.com/microsoft/fluentui-system-icons>, MIT License): `ic_fluent_star_12_regular`
(the Recommended pill) and `ic_fluent_person_12_regular` (the Preference pill). They live as
`x:String` resources in `Features/Common/Resources/FeatureIcons.xaml` (`BadgeRecommendedIconPath`,
`BadgePreferenceIconPath`) rather than as Segoe Fluent Icons glyphs so the same shape can be rendered
outside the app (the generated winhance.net docs).
