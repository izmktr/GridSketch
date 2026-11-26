using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GridSketch;

public partial class MainWindow
{
    private readonly Dictionary<string,bool> effectExpansion=[];
    private FrameworkElement? stylePanel;
    private static bool SupportsLayerStyles(SceneObject node)=>node.Kind != ObjectKind.Canvas;
    private bool CanAddLayerStyle()=>activeTab is not null && SelectedLayers().Count==1 && SupportsLayerStyles(Selected) && document.Editable(Selected) && Selected.Style.Effects.Count<32;
    private MenuItem StyleAddMenu()
    {
        var menu=new MenuItem {Header="スタイルを追加",IsEnabled=CanAddLayerStyle()};
        foreach(var kind in LayerEffect.Kinds)
        {var entry=new MenuItem {Header=kind};entry.Click+=(_,e)=>{e.Handled=true;AddLayerStyleKind(kind);};menu.Items.Add(entry);}
        return menu;
    }
    private void LayerStylesMenuOpened(object sender,RoutedEventArgs e)
    {
        if(e.Source!=LayerStylesMenu) return;
        LayerStylesMenu.Items.Clear();LayerStylesMenu.Items.Add(StyleAddMenu());
        var edit=new MenuItem {Header="レイヤースタイルを編集",IsEnabled=SelectedLayers().Count==1 && SupportsLayerStyles(Selected)};
        edit.Click+=(_,_)=>OpenLayerStyles(Selected.Id);LayerStylesMenu.Items.Add(edit);
    }
    private void AddLayerStyle()=>AddLayerStyleKind("縁取り");
    private void AddLayerStyleKind(string kind)
    {
        if(!CanAddLayerStyle()) return;
        string id=Selected.Id;
        Change(()=>{var node=document.Find(id)!;RequireEditable(node);node.Style.Effects.Add(LayerEffect.Create(kind));});
        OpenLayerStyles(id);
    }
    private void EditLayerEffect(string nodeId,string effectId,Action<List<LayerEffect>,LayerEffect> edit)
    {
        Change(()=>
        {
            var node=document.Find(nodeId)??throw new InvalidOperationException("対象のレイヤーがありません。");RequireEditable(node);
            var effect=node.Style.Effects.FirstOrDefault(e=>e.Id==effectId)??throw new InvalidOperationException("対象の効果がありません。");
            edit(node.Style.Effects,effect);
        });
    }
    private void OpenLayerStyles(string id)
    {
        if(document.Find(id) is not {} node || !SupportsLayerStyles(node)) return;
        CommitPropertyEdit();selectedId=id;layerAnchor=id;layerSelection.Clear();layerSelection.Add(id);
        propertySectionState.Set(node.Kind+"/レイヤースタイル",true);RefreshAll();
        if(stylePanel?.Parent is FrameworkElement body && body.Parent is FrameworkElement section)
        {
            section.UpdateLayout();
            for(DependencyObject? parent=section;parent is not null;parent=VisualTreeHelper.GetParent(parent))
                if(parent is ScrollViewer scroll)
                {scroll.ScrollToVerticalOffset(scroll.VerticalOffset+section.TranslatePoint(new Point(),scroll).Y);scroll.UpdateLayout();break;}
        }
    }
    private object LayerHeader(SceneObject node)
    {
        if(node.Style.Effects.Count==0 || !SupportsLayerStyles(node)) return node.Label;
        var row=new StackPanel {Orientation=Orientation.Horizontal};row.Children.Add(new TextBlock {Text=node.Label,VerticalAlignment=VerticalAlignment.Center});
        var fx=new Button {Content="fx",FontStyle=FontStyles.Italic,Padding=new Thickness(3,0,3,0),Margin=new Thickness(5,0,0,0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip="レイヤースタイルを編集"};
        AutomationProperties.SetName(fx,"レイヤースタイル："+node.Name);fx.Click+=(_,e)=>{e.Handled=true;OpenLayerStyles(node.Id);};row.Children.Add(fx);return row;
    }
    private void LayerStyleProperties(SceneObject node)
    {
        var container=new StackPanel();stylePanel=container;Properties.Children.Add(container);
        var add=new Button {Content="スタイルを追加 ▾",HorizontalAlignment=HorizontalAlignment.Left};container.Children.Add(add);
        AutomationProperties.SetName(add,"スタイルを追加");add.Click+=(_,_)=>
        {
            CommitPropertyEdit();var popup=new ContextMenu {PlacementTarget=add,Placement=PlacementMode.Bottom};var root=StyleAddMenu();
            foreach(var kind in LayerEffect.Kinds)
            {var entry=new MenuItem {Header=kind,IsEnabled=root.IsEnabled};entry.Click+=(_,_)=>AddLayerStyleKind(kind);popup.Items.Add(entry);}
            popup.IsOpen=true;
        };
        foreach(var original in node.Style.Effects)
        {
            string id=original.Id,key=node.Id+":"+id;
            LayerEffect Effect()=>node.Style.Effects.First(e=>e.Id==id);
            var body=new StackPanel {Margin=new Thickness(8,4,4,8)};
            body.Children.Add(new TextBlock {Text=original.Kind=="縁取り"?"縁の色・不透明度":"色・不透明度"});body.Children.Add(ColorEditor(original.Color,out var color));
            AutomationProperties.SetName(color,"効果 "+id+" の色");LiveText(color,()=>Effect().Color=color.Text);
            void Number(string label,string name,double value,double min,double max,Action<double> set)
            {
                body.Children.Add(NumericEditor(label,value,out var input,min,max));
                AutomationProperties.SetName(input,"効果 "+id+" の"+name);
                LiveText(input,()=>set(double.Parse(input.Text,System.Globalization.CultureInfo.CurrentCulture)));
            }
            if(original.Kind=="縁取り") Number("縁の太さ（外側 / px）","太さ",original.Width,0,64,v=>Effect().Width=v);
            if(original.Kind is "ドロップシャドウ" or "光彩（外側）")
                Number(original.Kind=="光彩（外側）"?"広がり（px）":"ぼかし（px）","ぼかし",original.Blur,0,128,v=>Effect().Blur=v);
            if(original.Kind=="ドロップシャドウ")
            {
                NumericPair(body,"横のずれ（px）",original.OffsetX,"縦のずれ（px）",original.OffsetY,out var x,out var y);
                AutomationProperties.SetName(x,"効果 "+id+" の横のずれ");AutomationProperties.SetName(y,"効果 "+id+" の縦のずれ");
                LiveText(x,()=>Effect().OffsetX=double.Parse(x.Text,System.Globalization.CultureInfo.CurrentCulture));
                LiveText(y,()=>Effect().OffsetY=double.Parse(y.Text,System.Globalization.CultureInfo.CurrentCulture));
            }
            var header=new DockPanel {LastChildFill=true};
            container.SizeChanged+=(_,_)=>header.Width=Math.Max(0,container.ActualWidth-24);
            var actions=new StackPanel {Orientation=Orientation.Horizontal};DockPanel.SetDock(actions,Dock.Right);header.Children.Add(actions);
            Button Action(string label,object content,Action click,bool enabled=true)
            {
                var button=new Button {Content=content,Width=26,Height=26,Padding=new Thickness(2),Margin=new Thickness(1,0,1,0),ToolTip=label,IsEnabled=enabled};
                AutomationProperties.SetName(button,label+" "+id);button.Click+=(_,e)=>{e.Handled=true;click();};return button;
            }
            int index=node.Style.Effects.IndexOf(original);
            actions.Children.Add(Action("効果を上へ","↑",()=>EditLayerEffect(node.Id,id,(list,e)=>{int i=list.IndexOf(e);if(i>0) {list.RemoveAt(i);list.Insert(i-1,e);}}),index>0));
            actions.Children.Add(Action("効果を下へ","↓",()=>EditLayerEffect(node.Id,id,(list,e)=>{int i=list.IndexOf(e);if(i<list.Count-1) {list.RemoveAt(i);list.Insert(i+1,e);}}),index<node.Style.Effects.Count-1));
            var trash=new Path {Data=Geometry.Parse("M2,4 L14,4 M5,4 L5,1 11,1 11,4 M3,4 L4,15 12,15 13,4 M6,6 L6,12 M10,6 L10,12"),Stroke=Brushes.DimGray,StrokeThickness=1.4,Width=16,Height=16,Stretch=Stretch.Uniform};
            actions.Children.Add(Action("効果を削除",trash,()=>EditLayerEffect(node.Id,id,(list,e)=>list.Remove(e))));
            var eye=new Path {Data=Geometry.Parse("M1,8 Q8,-2 15,8 Q8,18 1,8 M10,8 A2,2 0 1 1 6,8 A2,2 0 1 1 10,8"+(original.Enabled?"":" M1,1 L15,15")),Stroke=Brushes.DimGray,StrokeThickness=1.4,Width=16,Height=16,Stretch=Stretch.Uniform};
            var visibility=Action(original.Enabled?"効果を非表示":"効果を表示",eye,()=>EditLayerEffect(node.Id,id,(_,e)=>e.Enabled=!e.Enabled));DockPanel.SetDock(visibility,Dock.Left);header.Children.Add(visibility);
            header.Children.Add(new TextBlock {Text=original.Kind,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,8,0)});
            var expander=new Expander {Header=header,Content=body,IsExpanded=effectExpansion.GetValueOrDefault(key,true),HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,5,0,0)};
            AutomationProperties.SetName(expander,"効果 "+id);expander.Expanded+=(_,_)=>effectExpansion[key]=true;expander.Collapsed+=(_,_)=>effectExpansion[key]=false;container.Children.Add(expander);
        }
    }
}
