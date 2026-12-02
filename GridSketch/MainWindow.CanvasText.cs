using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GridSketch;

public partial class MainWindow
{
    private CanvasTextEditSession? canvasText;
    private string? canvasTextBefore;
    private bool startingCanvasText,canvasTextComposing,canvasTextQueued,clearingCanvasInput,endingCanvasText,canvasTextSelecting;
    private TextComposition? canvasComposition;
    private readonly DispatcherTimer canvasCaretTimer=new() {Interval=TimeSpan.FromMilliseconds(530)};
    private void InitializeCanvasTextEditing()
    {
        TextCompositionManager.AddPreviewTextInputStartHandler(CanvasTextInput,(_,e)=>{canvasTextComposing=true;canvasComposition=e.TextComposition;CanvasTextInput.Opacity=1;});
        CanvasTextInput.AddHandler(TextCompositionManager.PreviewTextInputEvent,new TextCompositionEventHandler(CanvasCompositionFinished),true);
        CanvasTextInput.AddHandler(TextCompositionManager.TextInputEvent,new TextCompositionEventHandler(CanvasCompositionFinished),true);
        canvasCaretTimer.Tick+=(_,_)=>{Surface.TextCaretVisible=!Surface.TextCaretVisible;Surface.InvalidateVisual();};
        PreviewMouseDown+=(_,e)=>
        {
            if(textFormatDialog || InTextFormatting(e.OriginalSource)) return;
            if(canvasText is null || e.OriginalSource is not Visual visual) return;
            if(visual==EditDocumentMenu || visual.IsDescendantOf(EditDocumentMenu) || visual==PasteClipboardMenu || visual.IsDescendantOf(PasteClipboardMenu)) return;
            if(visual!=Surface && !visual.IsDescendantOf(Surface) && visual!=CanvasTextInput && !visual.IsDescendantOf(CanvasTextInput)) EndCanvasTextEdit();
        };
        PreviewKeyDown+=CanvasTextKey;
    }
    private bool StartCanvasTextEdit(SceneObject node,Point point)
    {
        if(Surface.CleanPreview || node.Kind is not (ObjectKind.Text or ObjectKind.TextFrame) || !document.Shown(node) || !document.Editable(node) || document.SelectionOwner(node) is not null) return false;
        EndCanvasTextEdit();CommitPropertyEdit();FinishDrag();GridInput.Visibility=Visibility.Collapsed;
        BreakUndoMerge();canvasTextBefore=document.Snapshot();canvasText=new(document,node);Surface.TextEdit=canvasText;
        canvasText.SelectAt(Surface.ToLocal(node,point));
        Surface.ActiveCell=null;Surface.RangeEnd=null;Surface.HoveredTextFrameHandle=null;
        startingCanvasText=true;
        try {UpdateCanvasTextCaret();CanvasTextInput.Focus();canvasCaretTimer.Start();} finally {startingCanvasText=false;}
        if(Mouse.LeftButton==MouseButtonState.Pressed) {canvasTextSelecting=true;Surface.CaptureMouse();}
        Status.Text="文字を編集中。枠外クリック／Ctrl+Enter／Escで終了します。";return true;
    }
    private void UpdateCanvasTextCaret()
    {
        if(canvasText is not {} edit) return;
        var world=document.World(edit.Node).Transform(edit.Current.Position);
        var point=Surface.TranslatePoint(new Point(world.X+Surface.OriginX,world.Y+Surface.OriginY),InputOverlay);
        Canvas.SetLeft(CanvasTextInput,point.X);Canvas.SetTop(CanvasTextInput,point.Y-edit.Node.FontSize*Zoom.Value/2);
        CanvasTextInput.FontFamily=new FontFamily(edit.Node.Font);CanvasTextInput.FontSize=Math.Clamp(edit.Node.FontSize*Zoom.Value,8,512);
        CanvasTextInput.Height=Math.Max(24,CanvasTextInput.FontSize*1.5);CanvasTextInput.Visibility=Visibility.Visible;
        refreshTextFormatting?.Invoke();
        CanvasTextInput.Opacity=canvasTextComposing?1:0;Surface.TextCaretVisible=true;Surface.InvalidateVisual();
    }
    private void EditCanvasText(Action<CanvasTextEditSession> action)
    {
        if(canvasText is not {} edit) return;
        try
        {
            action(edit);document.CapturePartOverrides(SceneDocument.Restore(canvasTextBefore!));document.Validate();
            edit.Rebuild();RefreshSurface();UpdateCanvasTextCaret();UpdateTabHeaders();
            Title=$"{(Dirty?"* ":"")}{(path is null?"無題":System.IO.Path.GetFileName(path))} — GridSketch";
            CommandManager.InvalidateRequerySuggested();
        }
        catch(InvalidOperationException ex) {Status.Text=ex.Message;}
    }
    private void CanvasCompositionFinished(object sender,TextCompositionEventArgs e)
    {
        canvasTextComposing=false;canvasComposition=null;QueueCanvasTextInput();
    }
    private void CanvasTextInputChanged(object sender,TextChangedEventArgs e)
    {
        if(!clearingCanvasInput && !canvasTextComposing) QueueCanvasTextInput();
    }
    private void QueueCanvasTextInput()
    {
        if(canvasTextQueued || canvasText is null) return;canvasTextQueued=true;
        var owner=canvasText;
        Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>
        {
            canvasTextQueued=false;if(canvasText!=owner || canvasTextComposing) return;FlushCanvasTextInput();
        }));
    }
    private void FlushCanvasTextInput()
    {
        if(canvasText is null || canvasTextComposing) return;
        var input=CanvasTextInput.Text;
        clearingCanvasInput=true;CanvasTextInput.Clear();clearingCanvasInput=false;
        if(input.Length>0) EditCanvasText(e=>e.Replace(input));
        UpdateCanvasTextCaret();
    }
    private void CompleteCanvasComposition()
    {
        if(canvasTextComposing && canvasComposition is {} composition) TextCompositionManager.CompleteComposition(composition);
        canvasTextComposing=false;canvasComposition=null;FlushCanvasTextInput();
    }
    private void EndCanvasTextEdit()
    {
        if(canvasText is null || endingCanvasText || startingCanvasText) return;
        endingCanvasText=true;
        try
        {
            CompleteCanvasComposition();var before=canvasTextBefore;canvasText=null;canvasTextBefore=null;canvasTextQueued=false;Surface.TextEdit=null;
            canvasCaretTimer.Stop();canvasTextSelecting=false;Surface.ReleaseMouseCapture();CanvasTextInput.Visibility=Visibility.Collapsed;
            clearingCanvasInput=true;CanvasTextInput.Clear();clearingCanvasInput=false;
            if(before is not null && before!=document.Snapshot()) {RecordUndo(before,null);RefreshPages();}
            BreakUndoMerge();Surface.Cursor=null;Status.Text="文字編集を終了しました。";Surface.InvalidateVisual();UpdateTabHeaders();CommandManager.InvalidateRequerySuggested();
        }
        finally {endingCanvasText=false;}
    }
    private void CanvasTextInputLostFocus(object sender,KeyboardFocusChangedEventArgs e)
    {
        if(textFormatDialog || InTextFormatting(e.NewFocus)) return;
        if(e.NewFocus is Visual visual && (visual==EditDocumentMenu || visual.IsDescendantOf(EditDocumentMenu) || visual==PasteClipboardMenu || visual.IsDescendantOf(PasteClipboardMenu))) return;
        EndCanvasTextEdit();
    }
    private bool CanvasTextMouseDown(Point point)
    {
        if(canvasText is not {} edit) return false;
        CompleteCanvasComposition();var local=Surface.ToLocal(edit.Node,point);
        if(!edit.HitBounds.Contains(local)) {EndCanvasTextEdit();return false;}
        edit.SelectAt(local,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));canvasTextSelecting=true;
        CanvasTextInput.Focus();Surface.CaptureMouse();UpdateCanvasTextCaret();return true;
    }
    private bool CanvasTextMouseMove(Point point)
    {
        if(canvasText is not {} edit) return false;
        if(canvasTextSelecting) edit.SelectAt(Surface.ToLocal(edit.Node,point),true);
        Surface.Cursor=Cursors.IBeam;UpdateCanvasTextCaret();return true;
    }
    private bool CanvasTextMouseUp(Point point)
    {
        if(canvasText is null) return false;
        if(canvasTextSelecting) CanvasTextMouseMove(point);
        canvasTextSelecting=false;Surface.ReleaseMouseCapture();return true;
    }
    private void CanvasTextKey(object sender,KeyEventArgs e)
    {
        if(InTextFormatting(Keyboard.FocusedElement) || textFormatDialog) return;
        if(e.Handled || canvasText is null || canvasTextComposing || e.Key==Key.ImeProcessed) return;
        var modifiers=Keyboard.Modifiers;bool control=modifiers.HasFlag(ModifierKeys.Control),shift=modifiers.HasFlag(ModifierKeys.Shift);
        if(modifiers.HasFlag(ModifierKeys.Alt)) return;
        if(control && e.Key is Key.S or Key.O or Key.N or Key.W or Key.F4 or Key.Tab)
        {EndCanvasTextEdit();return;}
        FlushCanvasTextInput();
        if(e.Key==Key.Escape || control && e.Key==Key.Enter)
        {EndCanvasTextEdit();Viewport.Focus();e.Handled=true;return;}
        if(control)
        {
            if(e.Key is Key.Z or Key.Y) {EndCanvasTextEdit();if(e.Key==Key.Z) Undo();else Redo();Viewport.Focus();e.Handled=true;return;}
            if(canvasText.Node.Kind==ObjectKind.Text && e.Key is Key.B or Key.I or Key.U) {ToggleTextFormat(e.Key==Key.B?"bold":e.Key==Key.I?"italic":"underline");e.Handled=true;return;}
            if(e.Key==Key.A) {canvasText.SelectAll();UpdateCanvasTextCaret();e.Handled=true;return;}
            if(e.Key is Key.C or Key.X)
            {
                if(canvasText.SelectedText.Length>0) Try(()=>{Clipboard.SetText(canvasText.SelectedText);if(e.Key==Key.X) EditCanvasText(t=>t.Replace(""));});
                e.Handled=true;return;
            }
            if(e.Key==Key.V) {Try(()=>{if(Clipboard.ContainsText()) EditCanvasText(t=>t.Replace(Clipboard.GetText()));});e.Handled=true;return;}
        }
        if(e.Key==Key.Enter) {EditCanvasText(t=>t.Replace("\n"));e.Handled=true;return;}
        if(e.Key is Key.Back or Key.Delete) {EditCanvasText(t=>t.Delete(e.Key==Key.Back));e.Handled=true;return;}
        if(e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {canvasText.Move(e.Key,shift,control);UpdateCanvasTextCaret();e.Handled=true;}
    }
}
