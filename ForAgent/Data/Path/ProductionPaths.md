# Production Paths

## SOURCE
- Scene: `Assets/00_BerverageFactory/Scenes/BerverageFactory.unity`
- LineController: `[FBF] LineController [LineController]`
- Scene state: NO_UNSAVED_CHANGES_DETECTED
- Snapshot source: current serialized Editor state; the scene asset is not saved by this export.

## READ_GUIDE
- Read only the requested route chapter: `NORMAL` or `FIGURE`.
- Each line is one serialized connection: PrevUnit -> ordered Conveyers -> NextUnit.
- `[Type]` is the Unity component type. Converter directions are listed in serialized order in `directions={converter@local(x,y,z),...}` after the connection graph.
- `END` is a null NextUnit on the last Production connection; `NULL` is another explicit null; `MISSING` is a broken reference.
- `path=` appears only when distinct objects share the same name and component type; each path segment has a sibling index for disambiguation.

## NORMAL
Normal Production
Production: Unit_BlowModular [Unit_BlowModular] -> CB_Blow-)Filler [Unit_ConveyerBelt] -> Unit_Filler [Unit_Filler]
Production: Unit_Filler [Unit_Filler] -> CB_Filler-)Capper [Unit_ConveyerBelt] -> Unit_Capper [Unit_Capper]
Production: Unit_Capper [Unit_Capper] -> CB_Capper-)Inspector(Fill/Cap) [Unit_ConveyerBelt] -> Unit_Inspector_FillingCapping [Unit_Inspector_FillingCapping]
Production: Unit_Inspector_FillingCapping [Unit_Inspector_FillingCapping] -> CB_Inspector(Fill/Cap)-)FigureInsert [Unit_ConveyerBelt] -> Converter_Bypass_Lower [ConverterConveyer] -> BypassConveyer_LowerToCorner [Unit_ConveyerBelt] -> Converter_Bypass_Upper [Unit_ConveyerBelt] -> BypassConveyer_Corner [Unit_ConveyerBelt] -> Converter_Bypass_Upper (1) [Unit_ConveyerBelt] -> BypassConveyer_CornerToUpper [Unit_ConveyerBelt] -> Converter_Bypass_Lower (1) [ConverterConveyer] -> CB_Coder-)Inspector(Label/Code) [Unit_ConveyerBelt] -> Unit_Labeler [Unit_Labeler] ; directions={Converter_Bypass_Lower [ConverterConveyer]@local(0.7071067,0,-0.7071069),Converter_Bypass_Lower (1) [ConverterConveyer]@local(0.707106769,0,0.707106769)}
Production: Unit_Labeler [Unit_Labeler] -> CB_Capper-)Inspector(Fill/Cap) (2) [Unit_ConveyerBelt] -> Unit_Coder [Unit_Coder]
Production: Unit_Coder [Unit_Coder] -> CB_Capper-)Inspector(Fill/Cap) (1) [Unit_ConveyerBelt] -> A09_Label/Code Inspection [Unit_Inspector_LabelingCoding]
Production: A09_Label/Code Inspection [Unit_Inspector_LabelingCoding] -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#1 -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#3 -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#2 -> Unit_Packager [Unit_Packager]
Production: Unit_Packager [Unit_Packager] -> CB(Buffer)_Packager-)Palletizer [Unit_ConveyerBelt] -> Unit_Palletizer [Unit_Palletizer]
Production: Unit_Palletizer [Unit_Palletizer] -> CB_Palletizer-)Stretcher [Unit_ConveyerBelt] -> Unit_Stretcher [Unit_Stretcher]
Production: Unit_Stretcher [Unit_Stretcher] -> CB_Stretcher-)FinishedGoods [Unit_ConveyerBelt] -> END
## FIGURE
Figure Production
Production: Unit_BlowModular [Unit_BlowModular] -> CB_Blow-)Filler [Unit_ConveyerBelt] -> Unit_Filler [Unit_Filler]
Production: Unit_Filler [Unit_Filler] -> CB_Filler-)Capper [Unit_ConveyerBelt] -> Unit_Capper [Unit_Capper]
Production: Unit_Capper [Unit_Capper] -> CB_Capper-)Inspector(Fill/Cap) [Unit_ConveyerBelt] -> Unit_Inspector_FillingCapping [Unit_Inspector_FillingCapping]
Production: Unit_Inspector_FillingCapping [Unit_Inspector_FillingCapping] -> CB_Inspector(Fill/Cap)-)FigureInsert [Unit_ConveyerBelt] -> Converter_Bypass_Lower [ConverterConveyer] -> CB(Buffer)_Inspector(Fill/Cap)-)FigureInsert [Unit_ConveyerBelt] -> Unit_FigureInserter [Unit_FigureInserter] ; directions={Converter_Bypass_Lower [ConverterConveyer]@local(-1.19209275E-07,0,-1)}
Production: Unit_FigureInserter [Unit_FigureInserter] -> CB_FigureInsert-)Inspector(Figure) [Unit_ConveyerBelt] path=GroupCB_FigureInsertToFigureInspection#30/CB_FigureInsert-)Inspector(Figure)#1 -> CB_FigureInsert-)Inspector(Figure) [Unit_ConveyerBelt] path=GroupCB_FigureInsertToFigureInspection#30/CB_FigureInsert-)Inspector(Figure)#2 -> CB_FigureInsert-)Inspector(Figure) [Unit_ConveyerBelt] path=GroupCB_FigureInsertToFigureInspection#30/CB_FigureInsert-)Inspector(Figure)#3 -> Unit_Inspector_Figure [Unit_Inspector_Figure]
Production: Unit_Inspector_Figure [Unit_Inspector_Figure] -> CB_Inspector(Figure)-)Labeler [Unit_ConveyerBelt] -> CB_FigureInsert-)Inspector(Figure) (2) [Unit_ConveyerBelt] -> CB_FigureInsert-)Inspector(Figure) (1) [Unit_ConveyerBelt] -> Converter_Bypass_Lower (1) [ConverterConveyer] -> CB_Coder-)Inspector(Label/Code) [Unit_ConveyerBelt] -> Unit_Labeler [Unit_Labeler] ; directions={Converter_Bypass_Lower (1) [ConverterConveyer]@local(1.19209275E-07,0,1)}
Production: Unit_Labeler [Unit_Labeler] -> CB_Capper-)Inspector(Fill/Cap) (2) [Unit_ConveyerBelt] -> Unit_Coder [Unit_Coder]
Production: Unit_Coder [Unit_Coder] -> CB_Capper-)Inspector(Fill/Cap) (1) [Unit_ConveyerBelt] -> A09_Label/Code Inspection [Unit_Inspector_LabelingCoding]
Production: A09_Label/Code Inspection [Unit_Inspector_LabelingCoding] -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#1 -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#3 -> CB_Inspector(Label/Code)-)Packager [Unit_ConveyerBelt] path=GroupCB_LabelCodeInspectionToPackager#37/CB_Inspector(Label/Code)-)Packager#2 -> Unit_Packager [Unit_Packager]
Production: Unit_Packager [Unit_Packager] -> CB(Buffer)_Packager-)Palletizer [Unit_ConveyerBelt] -> Unit_Palletizer [Unit_Palletizer]
Production: Unit_Palletizer [Unit_Palletizer] -> CB_Palletizer-)Stretcher [Unit_ConveyerBelt] -> Unit_Stretcher [Unit_Stretcher]
Production: Unit_Stretcher [Unit_Stretcher] -> CB_Stretcher-)FinishedGoods [Unit_ConveyerBelt] -> END
Reject: Unit_Inspector_Figure [Unit_Inspector_Figure] -> CB_FigureRollback [Unit_ConveyerBelt] path=GroupCB_FigureRollback#33/CB_FigureRollback#1 -> CB_FigureRollback [Unit_ConveyerBelt] path=GroupCB_FigureRollback#33/CB_FigureRollback#3 -> CB_FigureRollback [Unit_ConveyerBelt] path=GroupCB_FigureRollback#33/CB_FigureRollback#2 -> CB(Buffer)_Inspector(Fill/Cap)-)FigureInsert [Unit_ConveyerBelt] -> Unit_FigureInserter [Unit_FigureInserter]
