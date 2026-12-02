using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace GridSketch;

public partial class MainWindow
{
    private bool NativePasteEditor(object? target)=>target is TextBoxBase or PasswordBox && target!=GridInput && target!=CanvasTextInput;
    private void InitializeClipboardPaste()
    {
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste,
            (_,e)=>
            {
                if(NativePasteEditor(e.OriginalSource) || NativePasteEditor(Keyboard.FocusedElement)) return;
                Try(()=>PasteClipboardData(Clipboard.GetDataObject()));e.Handled=true;
            },
            (_,e)=>{e.CanExecute=activeTab is not null;e.Handled=true;}));
        // A CommandBinding's PreviewExecuted marks the command handled even when
        // its delegate returns without doing anything. Routed-event handlers let
        // native property editors keep their own paste/selection/undo behavior.
        CommandManager.AddPreviewCanExecuteHandler(this,(_,e)=>
        {
            if(e.Command!=ApplicationCommands.Paste || NativePasteEditor(e.OriginalSource) || NativePasteEditor(Keyboard.FocusedElement)) return;
            if(canvasText is null && Keyboard.FocusedElement!=GridInput) return;
            e.CanExecute=activeTab is not null && !canvasTextComposing && !gridComposing;e.Handled=true;
        });
        CommandManager.AddPreviewExecutedHandler(this,(_,e)=>
        {
            if(e.Command!=ApplicationCommands.Paste || NativePasteEditor(e.OriginalSource) || NativePasteEditor(Keyboard.FocusedElement)) return;
            if(canvasText is null && Keyboard.FocusedElement!=GridInput) return;
            Try(()=>PasteClipboardData(Clipboard.GetDataObject()));e.Handled=true;
        });
    }
    private void PasteClipboardData(IDataObject? data)
    {
        if(data is null || activeTab is null || NativePasteEditor(Keyboard.FocusedElement)) return;
        string? text=data.GetDataPresent(DataFormats.UnicodeText)?data.GetData(DataFormats.UnicodeText) as string:
            data.GetDataPresent(DataFormats.Text)?data.GetData(DataFormats.Text) as string:null;
        if(canvasText is not null)
        {
            if(text is not null && !canvasTextComposing) {FlushCanvasTextInput();EditCanvasText(edit=>edit.Replace(text));}
            return;
        }
        if(Keyboard.FocusedElement==GridInput)
        {
            if(text is not null && !gridComposing && CanTypeInGrid) {CommitGridInput(text);FocusGridInput();}
            return;
        }
        // Native text controls normally consume Paste before it reaches the window.
        // Never fall back to creating an object when a text editor has focus.
        if(Keyboard.FocusedElement is TextBoxBase or PasswordBox) return;
        var image=ClipboardImage(data);
        if(image is null && string.IsNullOrEmpty(text)) return;
        if(image is null && text!.Length>10000) throw new InvalidOperationException("フリーテキストは10000文字以下にしてください。");
        BreakUndoMerge();
        Change(()=>
        {
            var (parent,index)=AddPlacement(false);RequireEditable(parent);
            var node=new SceneObject {Kind=image is null?ObjectKind.Text:ObjectKind.Image,Name=image is null?"フリーテキスト":"画像",ImageData=image};
            InitializeObjectLayout(node,parent);
            if(image is null) node.Text=text!;
            if(node.Kind==ObjectKind.Image && parent.Kind==ObjectKind.Grid && !node.GridColumn.HasValue)
            {node.SnapToCell=true;node.Column=Surface.ActiveCell?.Column??0;node.Row=Surface.ActiveCell?.Row??0;}
            InsertAddedObject(parent,index,node);
            if(parent.IsStateSelector)
            {
                var name=node.Name;int suffix=1;
                while(parent.Children.Any(c=>c!=node && c.Name==node.Name))node.Name=$"{name} {++suffix}";
                SceneDocument.AssignNewState(parent,node);
            }
            layerSelection.Clear();layerSelection.Add(node.Id);
        });
        BreakUndoMerge();
    }
    internal static byte[]? ClipboardImage(IDataObject data)
    {
        // Prefer PNG to preserve transparency from applications that also publish a bitmap.
        if(data.GetDataPresent("PNG") && data.GetData("PNG") is {} png)
        {
            byte[]? bytes=png as byte[];
            if(png is Stream stream)
            {
                long original=stream.CanSeek?stream.Position:0;
                try
                {
                    if(stream.CanSeek)stream.Position=0;
                    using var copy=new MemoryStream();var buffer=new byte[8192];int read;
                    while((read=stream.Read(buffer,0,buffer.Length))>0)
                    {if(copy.Length+read>20_000_000)throw new InvalidOperationException("画像は20MB以下にしてください。");copy.Write(buffer,0,read);}
                    bytes=copy.ToArray();
                }
                finally {if(stream.CanSeek)stream.Position=original;}
            }
            if(bytes is not null)
            {
                if(bytes.Length>20_000_000)throw new InvalidOperationException("画像は20MB以下にしてください。");
                _=Document.DecodeImage(bytes);return bytes.ToArray();
            }
        }
        if(data.GetData(DataFormats.Bitmap) is not BitmapSource bitmap) return null;
        if((long)bitmap.PixelWidth*bitmap.PixelHeight>40_000_000) throw new InvalidOperationException("画像は4000万画素以下にしてください。");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=new MemoryStream();encoder.Save(output);
        if(output.Length>20_000_000)throw new InvalidOperationException("画像は20MB以下にしてください。");
        return output.ToArray();
    }
}
