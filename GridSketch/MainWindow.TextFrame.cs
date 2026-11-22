using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GridSketch;

public partial class MainWindow
{
    private void TextFrameToggle(string label,string first,string second,bool value,Action<bool> set)
    {
        Label(label);var row=new StackPanel {Orientation=Orientation.Horizontal};Properties.Children.Add(row);
        foreach(bool choice in new[]{false,true})
        {
            var button=new ToggleButton {Content=choice?second:first,IsChecked=value==choice,MinWidth=90,Margin=new Thickness(0,0,6,6),Padding=new Thickness(8,4,8,4),Style=(Style)FindResource("IconToggleStyle")};
            button.Click+=(_,_)=>Change(()=>{RequireEditable(Selected);set(choice);});row.Children.Add(button);
        }
    }
    private void TextFrameProperties(SceneObject node)
    {
        var dimensions=new TextBlock {Margin=new Thickness(0,4,0,6)};Properties.Children.Add(dimensions);
        void UpdateSize() {var size=new TextFrameMetrics(node).Size;dimensions.Text=$"枠サイズ：{size.Width:0.##} × {size.Height:0.##} px";}
        propertySectionSummaries.Add(UpdateSize);UpdateSize();
        TextFrameToggle("組方向","横書き →","縦書き ↓",node.TextFrame.Vertical,v=>node.TextFrame.Vertical=v);
        Pair("1行の文字数",node.TextFrame.Characters,v=>node.TextFrame.Characters=(int)v,"1段の行数",node.TextFrame.Lines,v=>node.TextFrame.Lines=(int)v,integer:true);
        Pair("段数",node.TextFrame.Sections,v=>{if(v!=Math.Truncate(v)) throw new ArgumentException("段数は整数で指定してください。");node.TextFrame.Sections=checked((int)v);},"段間隔（px）",node.TextFrame.SectionGap,v=>node.TextFrame.SectionGap=v);
        TextFrameToggle("文字送り","倍率（%）","固定（px）",node.TextFrame.FixedCharacterAdvance,v=>node.TextFrame.FixedCharacterAdvance=v);
        Number(node.TextFrame.FixedCharacterAdvance?"文字送り（px）":"文字送り（%）",node.TextFrame.FixedCharacterAdvance?node.TextFrame.CharacterPixels:node.TextFrame.CharacterPercent,v=>{if(node.TextFrame.FixedCharacterAdvance) node.TextFrame.CharacterPixels=v;else node.TextFrame.CharacterPercent=v;});
        TextFrameToggle("行送り","倍率（%）","固定（px）",node.TextFrame.FixedLineAdvance,v=>node.TextFrame.FixedLineAdvance=v);
        Number(node.TextFrame.FixedLineAdvance?"行送り（px）":"行送り（%）",node.TextFrame.FixedLineAdvance?node.TextFrame.LinePixels:node.TextFrame.LinePercent,v=>{if(node.TextFrame.FixedLineAdvance) node.TextFrame.LinePixels=v;else node.TextFrame.LinePercent=v;});
        Pair("左余白（px）",node.TextFrame.Left,v=>node.TextFrame.Left=v,"右余白（px）",node.TextFrame.Right,v=>node.TextFrame.Right=v);
        Pair("上余白（px）",node.TextFrame.Top,v=>node.TextFrame.Top=v,"下余白（px）",node.TextFrame.Bottom,v=>node.TextFrame.Bottom=v);
        Check("禁則処理を有効にする",node.TextFrame.Kinsoku,v=>node.TextFrame.Kinsoku=v);
        Button("プロジェクトの組版設定…",OpenTextCompositionSettings);
        if(activeTab?.Owner is not null)
        {
            var button=(Button)Properties.Children[Properties.Children.Count-1];button.IsEnabled=false;button.ToolTip="組版設定は元のプロジェクトのタブで変更してください。";
        }
    }
    private void OpenTextFrameEditor(SceneObject node)
    {
        CommitPropertyEdit();RequireEditable(node);
        var dialog=new Window {Owner=this,Title="文章を編集 — "+node.Name,Width=700,Height=520,MinWidth=400,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel {Margin=new Thickness(14)};dialog.Content=root;
        var buttons=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);
        var ok=new Button {Content="OK",MinWidth=80};var cancel=new Button {Content="キャンセル",IsCancel=true,MinWidth=90};buttons.Children.Add(ok);buttons.Children.Add(cancel);
        var status=new TextBlock {Margin=new Thickness(0,8,0,8)};DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        var section=new Button {Content="改段を挿入",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(section,Dock.Top);root.Children.Add(section);
        var editor=new TextBox {Text=node.Text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=16,MaxLength=10000};root.Children.Add(editor);
        var preview=SceneDocument.Restore(document.Snapshot()).Find(node.Id)!;
        void Update() {preview.Text=editor.Text;var layout=TextFrameComposer.Compose(preview,document.TextRules);status.Text=$"未表示：{layout.HiddenCharacters}文字　／　禁則未解消：{layout.Violations.Count}行";}
        editor.TextChanged+=(_,_)=>Update();Update();
        section.Click+=(_,_)=>{editor.SelectedText="\f";editor.CaretIndex=editor.SelectionStart+editor.SelectionLength;editor.Focus();};
        ok.Click+=(_,_)=>Try(()=>{Change(()=>{RequireEditable(node);node.Text=editor.Text;});dialog.DialogResult=true;});
        dialog.Loaded+=(_,_)=>editor.Focus();dialog.ShowDialog();
    }
    private void OpenTextCompositionSettings()
    {
        CommitPropertyEdit();var draft=document.TextRules.Copy();
        var dialog=new Window {Owner=this,Title="プロジェクトの組版設定",Width=600,Height=590,MinWidth=420,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel {Margin=new Thickness(16)};dialog.Content=root;
        var footer=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var apply=new Button {Content="OK",IsDefault=true,MinWidth=80};footer.Children.Add(apply);footer.Children.Add(new Button {Content="キャンセル",IsCancel=true,MinWidth=90});
        var panel=new StackPanel();root.Children.Add(new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        TextBox Field(string label,string value) {panel.Children.Add(new TextBlock {Text=label,Margin=new Thickness(0,8,0,4)});var box=new TextBox {Text=value,TextWrapping=TextWrapping.Wrap,MinHeight=32};panel.Children.Add(box);return box;}
        var rotate=Field("縦書きで右90度回転する文字",draft.Rotate);var upright=Field("縦書きで正立させる文字（回転指定より優先）",draft.Upright);
        var start=Field("行頭に置かない文字",draft.NoLineStart);var end=Field("行末に置かない文字",draft.NoLineEnd);
        var limit=Field("最大詰め率（0～10%・調整は最大1文字）",draft.MaximumCompressionPercent.ToString(CultureInfo.CurrentCulture));
        TextCompositionRules Read() {var r=new TextCompositionRules {Rotate=rotate.Text,Upright=upright.Text,NoLineStart=start.Text,NoLineEnd=end.Text,MaximumCompressionPercent=double.Parse(limit.Text,CultureInfo.CurrentCulture)};r.Validate();return r;}
        void Fill(TextCompositionRules r) {rotate.Text=r.Rotate;upright.Text=r.Upright;start.Text=r.NoLineStart;end.Text=r.NoLineEnd;limit.Text=r.MaximumCompressionPercent.ToString(CultureInfo.CurrentCulture);}
        var defaults=new WrapPanel {Margin=new Thickness(0,12,0,12)};panel.Children.Add(defaults);
        void ActionButton(string title,Action action) {var b=new Button {Content=title,Margin=new Thickness(0,0,8,6)};b.Click+=(_,_)=>Try(action);defaults.Children.Add(b);}
        ActionButton("新規用の初期値から読み込む",()=>Fill(TextRuleDefaults.Load()));
        ActionButton("新規用の初期値に登録",()=>{TextRuleDefaults.Save(Read());Status.Text="新規プロジェクト用の組版初期値を保存しました。";});
        ActionButton("標準ルールに戻す",()=>Fill(new()));
        apply.Click+=(_,_)=>Try(()=>{var rules=Read();Change(()=>document.TextRules=rules);dialog.DialogResult=true;});
        dialog.ShowDialog();
    }
}
