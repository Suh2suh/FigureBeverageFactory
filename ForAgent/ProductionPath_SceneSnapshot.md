# Production Path Scene Snapshot

Source: `Assets/00_BerverageFactory/Scenes/BerverageFactory.unity`; controller: `[FBF] LineController`; Scene clean at inspection. This is a snapshot, not live state. Names below are hierarchy paths; `[Type]` denotes component type. Identical paths do not prove identical instances. Lists preserve serialized order; coordinates are omitted. Directions are local vectors rounded to three decimals.

## Common connections

1. `Unit_BlowModular` → `A03_Filling&Capping/Unit_Filler`: `GroupCB_BlowToFiller/CB_Blow-)Filler`.
2. `A03_Filling&Capping/Unit_Filler` → `A03_Filling&Capping/Unit_Capper`: `GroupCB_FillerToCapper/CB_Filler-)Capper`.
3. `A03_Filling&Capping/Unit_Capper` → `A04_Fill/Cap Inspection/Unit_Inspector_FillingCapping`: `GroupCB_CapperToFillCapInspection/CB_Capper-)Inspector(Fill/Cap)`.
4. `A08_Labelling&Coding/Unit_Labeler` → `A08_Labelling&Coding/Unit_Coder`: `CB_Capper-)Inspector(Fill/Cap) (2)`.
5. `A08_Labelling&Coding/Unit_Coder` → `A09_Label/Code Inspection` `[Unit_Inspector_LabelingCoding]`: `CB_Capper-)Inspector(Fill/Cap) (1)`.
6. `A09_Label/Code Inspection` → `A10_Packaging/Unit_Packager`: three ordered references named `GroupCB_LabelCodeInspectionToPackager/CB_Inspector(Label/Code)-)Packager`.
7. `A10_Packaging/Unit_Packager` → `A12_Palletizing/Unit_Palletizer`: `GroupCB_PackagerToPalletizer/CB(Buffer)_Packager-)Palletizer`.
8. `A12_Palletizing/Unit_Palletizer` → `A13_Stretching/Unit_Stretcher`: `GroupCB_PalletizerToStretcher/CB_Palletizer-)Stretcher`.
9. `A13_Stretching/Unit_Stretcher` → null: `GroupCB_StretcherToFinishedGoods/CB_Stretcher-)FinishedGoods`. Null is observed, not interpreted.

All common connections are `Production`; conveyor entries are `Unit_ConveyerBelt`, with no converter direction settings.

## Normal Production

After common connection 3, `A04_Fill/Cap Inspection/Unit_Inspector_FillingCapping` → `A08_Labelling&Coding/Unit_Labeler`, type `Production`, ordered conveyors:

1. `GroupCB_FillCapInspectionToFigureInsert/CB_Inspector(Fill/Cap)-)FigureInsert`
2. `Converter_Bypass_Lower` `[ConverterConveyer]`, direction `(0.707, 0.000, -0.707)`
3. `GroupCB_Bypass_FillCapToLabeler/BypassConveyer_LowerToCorner`
4. `GroupCB_Bypass_FillCapToLabeler/Converter_Bypass_Upper` `[Unit_ConveyerBelt]`
5. `GroupCB_Bypass_FillCapToLabeler/BypassConveyer_Corner`
6. `GroupCB_Bypass_FillCapToLabeler/Converter_Bypass_Upper (1)` `[Unit_ConveyerBelt]`
7. `BypassConveyer_CornerToUpper`
8. `Converter_Bypass_Lower (1)` `[ConverterConveyer]`, direction `(0.707, 0.000, 0.707)`
9. `GroupCB_CoderToLabelCodeInspection/CB_Coder-)Inspector(Label/Code)`

Then common connections 4–9. Unmarked conveyor entries are `Unit_ConveyerBelt`.

## Figure Production

After common connection 3:

1. `A04_Fill/Cap Inspection/Unit_Inspector_FillingCapping` → `A06_FigureInsertion/Unit_FigureInserter`: `GroupCB_FillCapInspectionToFigureInsert/CB_Inspector(Fill/Cap)-)FigureInsert` → `Converter_Bypass_Lower` `[ConverterConveyer]`, direction `(0.000, 0.000, -1.000)` → `GroupCB_FillCapInspectionToFigureInsert/CB(Buffer)_Inspector(Fill/Cap)-)FigureInsert`.
2. `A06_FigureInsertion/Unit_FigureInserter` → `A07_Figure Inspection/Unit_Inspector_Figure`: three ordered references named `GroupCB_FigureInsertToFigureInspection/CB_FigureInsert-)Inspector(Figure)`.
3. `A07_Figure Inspection/Unit_Inspector_Figure` → `A08_Labelling&Coding/Unit_Labeler`: `GroupCB_FigureInspectionToLabeler/CB_Inspector(Figure)-)Labeler` → `GroupCB_FigureInspectionToLabeler/CB_FigureInsert-)Inspector(Figure) (2)` → `GroupCB_FigureInspectionToLabeler/CB_FigureInsert-)Inspector(Figure) (1)` → `Converter_Bypass_Lower (1)` `[ConverterConveyer]`, direction `(0.000, 0.000, 1.000)` → `GroupCB_CoderToLabelCodeInspection/CB_Coder-)Inspector(Label/Code)`.

These three connections are `Production`. Then common connections 4–9. Unmarked conveyor entries are `Unit_ConveyerBelt`.

The Figure path also contains a `Reject` connection from `A07_Figure Inspection/Unit_Inspector_Figure` → `A06_FigureInsertion/Unit_FigureInserter`, ordered conveyors: three references named `GroupCB_FigureRollback/CB_FigureRollback`, followed by `GroupCB_FillCapInspectionToFigureInsert/CB(Buffer)_Inspector(Fill/Cap)-)FigureInsert`. No converter direction settings were listed.

The repeated paths above may refer to distinct same-named siblings or repeated references. This inspection did not capture stable IDs or sibling indexes; resolve that ambiguity before treating this as an instance-unique map. No claim is made about actual runtime behavior or whether the serialized Reject connection is currently used.
