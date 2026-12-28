# How a card gets into the game

**Short version:** every card is a clone of a real Armello card with the fields overwritten, and it has to be
registered in two separate files. Miss one and the card is simply invisible, with no error anywhere.

## The core technique: donor/clone + two-file registration

Every one of the 45 cards is built by cloning a real base-game card's data
object (`CardData`), then overwriting its fields. This works because
Armello's own asset format (Unity `.unity3d` bundles + `resources.assets`
+ `globalgamemanagers`, read via [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET))
exposes full field trees for inspection and editing, so building a card needs no
changes to the game's code. Where data alone wasn't enough, we read the game's
compiled code to learn how an effect behaves (for Feast of Ruin, by disassembling
`ConsumableCardEffects.GrantHealthForEachBane`) and changed the behaviour at runtime
with the BepInEx plugin. The game's code files are never edited or redistributed.

**A brand-new card needs registration in TWO separate files, not one:**

1. `resources.assets` — a standalone `MonoBehaviour` named
   `Card_<ID>~2048x1536` (the real `ResourceBundle` object).
2. `globalgamemanagers` — a `ResourceManager.m_Container` entry mapping
   the lowercase path string (`resourcebundles/card_<id>~2048x1536`) to
   that object's PathId.

Unity's `Resources.LoadAll<ResourceBundle>("ResourceBundles")` is a
path-string index into #2, not a type scan — a correctly-built object in
#1 is invisible to the game with no error anywhere if #2 is missing. This
exact gap caused a real bug once: seven early cards (WYL03/05/07/08/09/10/12)
shipped with correct data and correct, uniquely-named art bundle files on
disk, but had never actually been registered in `globalgamemanagers` at
all. A card "looking done" is not proof its registration completed — check
the live trace log or just try loading it.

**Both registration commands use a byte-splice technique, not a generic
field-tree `Clone()`.** A plain clone of these two specific object types
silently truncates their custom-script MonoBehaviour fields past the 4
built-in ones the generic class package (`classdata.tpk`) can resolve —
producing a corrupted object that crashes the game the moment anything
tries to load it, not at write time. `addatlasresourcebundle(batch)` and
`addresourcemanagerentry(batch)` in `ArmelloModTool/Program.cs` already
handle this correctly. Don't reimplement registration by hand.
