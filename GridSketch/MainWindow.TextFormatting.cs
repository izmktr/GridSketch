using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GridSketch;

public partial class MainWindow
{
    private FrameworkElement? textFormattingPanel;
    private Action? refreshTextFormatting;
    private bool textFormatDialog;
    private bool InTextFormatting(object? value)=>value is Visual visual && textFormattingPanel is {} panel && (visual==panel || visual.IsDescendantOf(panel));
    private TextFormat[] ActiveTextFormats()
    {
        if(canvasText is {} edit && edit.Node.Kind==ObjectKind.Text)
            return edit.SelectionEnd==edit.SelectionStart?[edit.InsertionFormat]:TextFormatting.Expand(edit.Node).Skip(edit.SelectionStart).Take(edit.SelectionEnd-edit.SelectionStart).ToArray();
        var formats=TextFormatting.Expand(Selected);return formats.Length==0?[new()]:formats;
    }
    private void ApplyTextFormat(Func<TextFormat,TextFormat> transform)
    {
        if(Selected.Kind!=ObjectKind.Text || !document.Editable(Selected))return;
        if(canvasText is {} edit)
        {
            CompleteCanvasComposition();
            if(edit.SelectionStart==edit.SelectionEnd) edit.PendingFormat=transform(edit.InsertionFormat with {});
            else EditCanvasText(session=>session.FormatSelection(transform));
            UpdateCanvasTextCaret();refreshTextFormatting?.Invoke();return;
        }
        Change(()=>TextFormatting.Store(Selected,TextFormatting.Expand(Selected).Select(f=>transform(f with {}))));
    }
    private void ToggleTextFormat(string kind)
    {
        bool Get(TextFormat f)=>kind switch {"bold"=>f.Bold,"italic"=>f.Italic,"underline"=>f.Underline,"strike"=>f.Strike,"super"=>f.Baseline=="super",_=>f.Baseline=="sub"};
        bool value=!ActiveTextFormats().All(Get);
        ApplyTextFormat(f=>kind switch {"bold"=>f with{Bold=value},"italic"=>f with{Italic=value},"underline"=>f with{Underline=value},"strike"=>f with{Strike=value},_=>f with{Baseline=value?kind:"normal"}});
    }
    private void TextFormattingProperties()
    {
        var panel=new StackPanel {Margin=new Thickness(0,6,8,6)};textFormattingPanel=panel;Properties.Children.Add(panel);
        panel.LostKeyboardFocus+=(_,e)=>
        {
            if(canvasText is null || textFormatDialog || InTextFormatting(e.NewFocus) || e.NewFocus==CanvasTextInput) return;
            if(e.NewFocus is Visual next && (next==EditDocumentMenu || next.IsDescendantOf(EditDocumentMenu) || next==PasteClipboardMenu || next.IsDescendantOf(PasteClipboardMenu))) return;
            EndCanvasTextEdit();
        };
        panel.Children.Add(new TextBlock {Text="文字修飾",FontWeight=FontWeights.SemiBold});
        var row=new WrapPanel();panel.Children.Add(row);var toggles=new List<(ToggleButton Button,Func<TextFormat,bool> Get)>();
        foreach(var (kind,label,tip) in new[]{("bold","B","太字（Ctrl+B）"),("italic","I","斜体（Ctrl+I）"),("underline","U","下線（Ctrl+U）"),("strike","S̶","取り消し線"),("super","x²","上付き"),("sub","x₂","下付き")})
        {
            var button=new ToggleButton {Content=label,Width=34,Height=30,Margin=new Thickness(2),IsThreeState=true,ToolTip=tip,Focusable=false};
            if(kind=="bold")button.FontWeight=FontWeights.Bold;if(kind=="italic")button.FontStyle=FontStyles.Italic;
            AutomationProperties.SetName(button,tip);row.Children.Add(button);
            button.Click+=(_,_)=>ToggleTextFormat(kind);
            toggles.Add((button,f=>kind switch {"bold"=>f.Bold,"italic"=>f.Italic,"underline"=>f.Underline,"strike"=>f.Strike,"super"=>f.Baseline=="super",_=>f.Baseline=="sub"}));
        }
        var fields=new WrapPanel();panel.Children.Add(fields);
        fields.Children.Add(new TextBlock {Text="選択文字のサイズ",VerticalAlignment=VerticalAlignment.Center});
        var size=new TextBox {Width=70,Margin=new Thickness(6,3,4,3),ToolTip="空欄でオブジェクトの文字サイズを使用"};AutomationProperties.SetName(size,"選択文字のサイズ");fields.Children.Add(size);
        bool dirty=false,updating=false;
        size.TextChanged+=(_,_)=>{if(!updating)dirty=true;};
        void Commit()
        {
            if(!dirty)return;dirty=false;
            if(string.IsNullOrWhiteSpace(size.Text))ApplyTextFormat(f=>f with{Size=null});
            else if(double.TryParse(size.Text,CultureInfo.CurrentCulture,out var number)&&double.IsFinite(number)&&number>=1&&number<=512)ApplyTextFormat(f=>f with{Size=number});
            else {Status.Text="文字サイズは1～512pxで指定してください。";refreshTextFormatting?.Invoke();}
        }
        size.LostKeyboardFocus+=(_,_)=>Commit();size.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();e.Handled=true;}};
        var colors=new WrapPanel();panel.Children.Add(colors);
        foreach(bool background in new[]{false,true})
        {
            var button=new Button {Content=background?"文字の背景色…":"選択文字の色…",Padding=new Thickness(6,4,6,4)};AutomationProperties.SetName(button,(string)button.Content);colors.Children.Add(button);
            button.Click+=(_,_)=>
            {
                var format=ActiveTextFormats()[0];ColorPicker.TryColor(background?format.Background??"#00000000":format.Color??Selected.Color,out var initial);
                var picker=new ColorPicker(initial){Owner=this};textFormatDialog=true;
                try {if(picker.ShowDialog()==true){var color=ColorPicker.Format(picker.SelectedColor);ApplyTextFormat(f=>background?f with{Background=color}:f with{Color=color});}}
                finally {textFormatDialog=false;if(canvasText is not null)CanvasTextInput.Focus();}
            };
        }
        var reset=new Button {Content="修飾を解除",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(6,4,6,4)};panel.Children.Add(reset);reset.Click+=(_,_)=>ApplyTextFormat(_=>new());
        refreshTextFormatting=()=>
        {
            if(Selected.Kind!=ObjectKind.Text)return;var formats=ActiveTextFormats();
            foreach(var (button,get) in toggles)button.IsChecked=formats.All(get)?true:formats.Any(get)?null:false;
            if(!size.IsKeyboardFocusWithin){updating=true;size.Text=formats.All(f=>f.Size==formats[0].Size)?formats[0].Size?.ToString(CultureInfo.CurrentCulture)??"":"";updating=false;dirty=false;}
        };
        refreshTextFormatting();
    }
}
