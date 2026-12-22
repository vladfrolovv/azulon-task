# Azulon Task

A small 3D inventory game made in Unity 6 for the Azulon test task.

A delivery van stops at a house. A pile of furniture waits on the sidewalk. You drag items into the van's cargo grid, deliver, get paid and upgrade the van. The cargo grid is the inventory, so the inventory is the game.

- **Play in the browser:** https://vladfrolovv.github.io/azulon-task-demo/
- **Video:** on the same page

## What is in it

- **Collection.** 35 items, each with a name, icon, description, size, value, rarity and rules. The catalogue in the top-right corner counts what you have delivered. New items are marked.
- **Acquiring items.** Grab an item from the pile and drop it in the van. A ghost shows where it lands: green when it fits, red with a reason when it does not. Right-click or `R` turns it.
- **Inventory.** The van's 3D cargo grid. Items stack, and you can take them back out.
- **Behaviours.** Heavy items must stand on the floor. Fragile items pay +25% when nothing rests on them and nothing when something does. Sets (living room, kitchen, game corner) pay more when they ride together.
- **Gamification.** Live pay preview, a load grade (80% full: +15%, 100% full: +50%), +50% for the first delivery of an item, best delivery, and four van levels that grow the grid from 24 to 72 cells.

## Run it

1. Open `azulon-task-unity/` in **Unity 6000.4.5f1**.
2. Open `Assets/AzulonTask/Scenes/Gameplay.unity` and press Play.

Progress is saved to a file. To start over, untick **Save Progress** on the `Game Context` object, or delete `progress.json` in the persistent data folder.

## How the code is built

```
Assets/AzulonTask/Scripts/
  Runtime/Models/        game rules in plain C#, no scene objects (assembly AzulonTask.Models)
    Cargo/               3D grid, placement checks
    Items/               ItemModel, ItemRule and the rules
    Economy/             payout, wallet, load grade
    Progress/            save data
    Game/                GameModel: the one entry point for every change
  Runtime/Controllers/   input and game flow
    App/                 GameController: creates the model and starts the game
    Packing/             PackingController: grab, turn, drop
    World/               DeliveryController: arrive, open, close, drive off
    UI/                  GameUiController: which screen is shown when
  Runtime/Views/         what the player sees
    World/               street, van, camera, cargo bay
    Packing/             pile, ghost, cargo grid
    UI/                  HUD, packing panel, item tooltip, result card
  Editor/                content tools, scene and prefab builders, playtests
Tests/EditMode/          cargo, payout and game model tests
```

Three rules hold the project together:

1. **Models never reference views, controllers or scene objects.** The rules can be tested without a scene.
2. **The game changes only through `GameModel`.** Views and controllers call it and listen to its events.
3. **New items and behaviours are data.** A new item is one asset. A new behaviour is one `ItemRule` subclass and one asset.

## Add an item

1. Put a model (FBX) under `Assets/AzulonTask/Art/`, and a PNG icon with the same file name under `Art/Kenney/Icons/`.
2. Select it and run **Azulon Task > Content > Create Item From Selected Model**. The tool measures the model, works out its size in cells, makes the item asset and its prefab, and adds it to the catalogue.
3. Fill in the name, description, rarity, value and rules in the Inspector. Press Play.

## Add a behaviour

Write one class. This is `HeavyRule`, a rule that is already in the game:

```csharp
[CreateAssetMenu(menuName = "Azulon Task/Rules/Heavy", fileName = "HeavyRule")]
public sealed class HeavyRule : ItemRule
{
    public override PlacementCheck CheckPlacement(in PlacementQuery query)
    {
        return query.Origin.y == 0
            ? PlacementCheck.Allowed
            : PlacementCheck.Refuse("Too heavy to stack: put it on the floor");
    }
}
```

Give your rule its own class and menu name. Then create its asset (for this one: **Create > Azulon Task > Rules > Heavy**) and add it to an item's rule list. The grid, the placement ghost and the payout ask every rule on their own. Override `Evaluate` instead to change the pay.

## Tests and tools

- **Edit-mode tests:** Window > General > Test Runner > EditMode.
- **Headless playtest:** plays three houses and saves screenshots to `Logs/Shots/Game`.

  ```bash
  Unity -batchmode -projectPath azulon-task-unity -executeMethod AzulonTask.Editor.Game.GameSceneCapture.Run
  ```
- **Web build:** **Azulon Task > Build Web (WebGL)**, or `-buildTarget WebGL -executeMethod AzulonTask.Editor.Game.WebBuild.Run`.
- **Gameplay video:** `-executeMethod AzulonTask.Editor.Game.GameVideoCapture.Run` (needs ffmpeg).

More detail on every system is in [`wiki/`](wiki/index.md).

## Credits

- Unity 6000.4, URP, Input System, uGUI and TextMeshPro. No third-party code.
- Models, icons and the Kenney Future font: [Kenney](https://kenney.nl), CC0.
