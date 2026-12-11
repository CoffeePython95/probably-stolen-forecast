# Forecast

A **Probably Stolen** mod that adds overnight forecasts to furnaces, hydroponics,
fridges and evaporators, plus water testing.

## Features

- **Furnace forecast** — hovering a furnace shows which metal ingots it will
  produce overnight (quantity and purity, e.g. `2× Metal Ingot: High Purity
  (+25%)`), together with the quality and efficiency breakpoints. The input
  items that will be consumed by the next smelt are also darkened.
- **Hydroponics forecast** — hovering a hydroponic machine shows:
  - the growth progress after the night (`12/40 → 20/40 (3 nights left)`),
  - how the water amount and purity will change,
  - the **real mineral content** of the water (as a percentage of the water
    itself, not of the whole container volume),
  - quality / performance / efficiency breakpoints.
- **Fridge forecast tag** — placing an item in a fridge adds a `[forecast]` tag
  showing the value change and which tag it will receive overnight
  (`[Forecast] Chilled (+20% value)`). The tag disappears as soon as the item is
  taken out of the fridge.
- **Evaporator forecast** — hovering an evaporator shows the module-based maximum
  recovery cap, how much liquid it will evaporate overnight and how much it will
  recover from the current bottle.
- **Clientele buyer values** — the Clientele panel also shows each buyer
  category's current showcase worth and next buyer-tier breakpoint
  (`current/breakpoint`), coloured red/yellow/green by bracket. The section
  title shows how many buyers the display case will bring
  (`Expected Buyers From Displayed Merchandise (2)`). A short note
  such as `(quality)`, `(tool)` or `(attractiveness)` explains when a shortcut
  rather than the displayed worth reached the bracket. Active events that move
  the price of a displayed type add a note such as `(+50% shortage)` or
  `(-40% surplus)`. The readout refreshes while the panel is open when the
  display case contents change.
- **Clientele event buyers** — active events that send a special customer are
  listed in the expected buyers forecast. Before the shutter opens the event is
  shown with the affected goods (e.g. `Seed Shortage (event buyer; Seed)`);
  once the customer is queued their name and buying type appear instead (e.g.
  `Farmer (Seed) (event: Seed Shortage)`).

## Install (players)

1. Go to the [latest release](../../releases/latest).
2. Download `Forecast-v<version>.zip`.
3. Extract the `ProductionForecast` folder from the zip into:

   ```text
   <Steam library>\steamapps\common\Probably Stolen\Mods\
   ```

4. Start the game, open **Mods**, trust/enable **Forecast**, and restart.

## Build from source

Requirements:

- Probably Stolen installed locally.
- .NET 8 SDK.

```powershell
.\build.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Probably Stolen" -Install
```

The build uses the game's own managed assemblies at compile time; no game
assemblies are redistributed. Pass `-GameDir` if the game is installed
elsewhere.

## Settings

Every feature can be toggled from the mod's settings screen:

- Furnace forecast
- Hydroponics forecast
- Evaporator forecast
- Fridge forecast tag
- Real mineral content
- Buyer category values
- Event forecast

## Notes

- The forecasts replicate the exact overnight logic of the vanilla machines, so
  they match what actually happens after you sleep.
- Tooltip text is currently hard-coded in English.

## License

[MIT](LICENSE)
