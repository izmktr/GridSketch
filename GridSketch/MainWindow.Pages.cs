using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GridSketch;

public partial class MainWindow
{
    private sealed record PageView(double Zoom,Point Center,string? Selected,List<string> Selection);
    private readonly Dictionary<string,PageView> fallbackPageViews=[];
    private Dictionary<string,PageView> pageViews=>activeTab?.PageViews??fallbackPageViews;
    private readonly Dictionary<string,(string Key,BitmapSource Image)> pageImages=[];
    private bool refreshingPages;
    private Point pageDragOrigin;
    private string? draggedPage;
    private void CapturePageView()
    {
        Viewport.UpdateLayout();
        pageViews[document.ActivePageId]=new(Zoom.Value,new((Viewport.HorizontalOffset+Viewport.ViewportWidth/2)/Zoom.Value-Surface.OriginX,
            (Viewport.VerticalOffset+Viewport.ViewportHeight/2)/Zoom.Value-Surface.OriginY),selectedId,layerSelection.ToList());
    }
    private void RestoreHistoryPage(string snapshot)
    {
        string previous=document.ActivePageId;CapturePageView();document=SceneDocument.Restore(snapshot);
        if(previous!=document.ActivePageId) RestorePageView();else RefreshAll();
    }
    private void FinishPageInput()
    {
        CommitPropertyEdit();FinishDrag();EndPan();
        if(!gridComposing && GridInput.Text.Length>0 && CanTypeInGrid) CommitGridInput(GridInput.Text);
        Keyboard.ClearFocus();
        clearingGridInput=true;GridInput.Clear();clearingGridInput=false;GridInput.Visibility=Visibility.Collapsed;
        Surface.ReleaseMouseCapture();BreakUndoMerge();
    }
    private void SwitchPage(string id)
    {
        if(id==document.ActivePageId || !document.Pages.Any(p=>p.Id==id)) return;
        FinishPageInput();CapturePageView();document.ActivePageId=id;
        RestorePageView();
    }
    private void RestorePageView()
    {
        pageViews.TryGetValue(document.ActivePageId,out var view);
        selectedId=view?.Selected??document.Canvas.Id;layerSelection.Clear();
        if(view is not null) foreach(var id in view.Selection) if(document.Find(id) is {} node && document.PageFor(node)?.Id==document.ActivePageId) layerSelection.Add(id);
        Surface.ActiveCell=null;Surface.RangeEnd=null;Surface.Selected=null;Surface.HoveredEdge=null;ClearCanvasPick();
        RefreshAll();
        if(view is null) CenterClick(this,new RoutedEventArgs());
        else
        {
            Zoom.Value=view.Zoom;Surface.EnsureZoomSpace(view.Center,new Size(Viewport.ViewportWidth/view.Zoom,Viewport.ViewportHeight/view.Zoom));Viewport.UpdateLayout();
            Viewport.ScrollToHorizontalOffset((view.Center.X+Surface.OriginX)*view.Zoom-Viewport.ViewportWidth/2);
            Viewport.ScrollToVerticalOffset((view.Center.Y+Surface.OriginY)*view.Zoom-Viewport.ViewportHeight/2);
        }
        Viewport.UpdateLayout();Surface.InvalidateVisual();Viewport.Focus();
    }
    private void RefreshPages()
    {
        if(PagesList is null || refreshingPages) return;refreshingPages=true;
        try
        {
            AddPageButton.IsEnabled=activeTab?.Owner is null;
            bool sameOrder=PagesList.Items.OfType<ListBoxItem>().Select(i=>i.Tag as string).SequenceEqual(document.Pages.Select(p=>p.Id));
            if(!sameOrder) PagesList.Items.Clear();
            SceneDocument? preview=null;
            string dependencies=JsonSerializer.Serialize(document.Parts,SceneDocument.JsonOptions)+JsonSerializer.Serialize(document.TextRules,SceneDocument.JsonOptions);
            foreach(var page in document.Pages)
            {
                string key=JsonSerializer.Serialize(page.Canvas,SceneDocument.JsonOptions)+dependencies;
                if(!pageImages.TryGetValue(page.Id,out var cached) || cached.Key!=key)
                {
                    preview??=SceneDocument.Restore(document.Snapshot());preview.ActivePageId=page.Id;
                    var renderer=new SceneRenderer(preview);var bounds=renderer.OutputBounds;
                    var visual=new DrawingVisual();using(var dc=visual.RenderOpen())
                    {
                        dc.DrawRectangle(Brushes.White,null,new Rect(0,0,140,110));
                        double scale=Math.Min(132/bounds.Width,102/bounds.Height);
                        dc.PushTransform(new MatrixTransform(scale,0,0,scale,(140-bounds.Width*scale)/2-bounds.X*scale,(110-bounds.Height*scale)/2-bounds.Y*scale));
                        dc.PushClip(new RectangleGeometry(bounds));dc.DrawRectangle(SceneRenderer.Brush(page.Canvas.Background),new Pen(Brushes.Gray,1/scale),bounds);dc.DrawDrawing(renderer.Drawing);dc.Pop();dc.Pop();
                    }
                    var bitmap=new RenderTargetBitmap(140,110,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();cached=(key,bitmap);pageImages[page.Id]=cached;
                }
                var panel=new StackPanel {Margin=new Thickness(4)};
                panel.Children.Add(new Image {Source=cached.Image,Height=110,Stretch=Stretch.Uniform});
                panel.Children.Add(new TextBlock {Text=$"{document.Pages.IndexOf(page)+1}  {page.Name}",TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,4,2,2)});
                var item=sameOrder?(ListBoxItem)PagesList.Items[document.Pages.IndexOf(page)]:new ListBoxItem {Tag=page.Id,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                item.Content=panel;item.ToolTip=page.Name;
                var menu=new ContextMenu();item.ContextMenu=menu;
                void Entry(string name,Action action,bool enabled=true) {var m=new MenuItem {Header=name,IsEnabled=enabled};m.Click+=(_,_)=>{SwitchPage(page.Id);action();};menu.Items.Add(m);}
                Entry("次にページを追加",()=>AddPage(false),activeTab?.Owner is null);Entry("ページを複製",()=>AddPage(true),activeTab?.Owner is null);Entry("名前を変更…",RenamePage);
                Entry("前へ移動",()=>Change(()=>document.MovePage(page.Id,document.Pages.IndexOf(page)-1)),document.Pages.IndexOf(page)>0);
                Entry("後ろへ移動",()=>Change(()=>document.MovePage(page.Id,document.Pages.IndexOf(page)+1)),document.Pages.IndexOf(page)<document.Pages.Count-1);
                Entry("ページを削除",()=>{FinishPageInput();Change(()=>document.DeletePage(page.Id));RestorePageView();},document.Pages.Count>1);
                if(!sameOrder) PagesList.Items.Add(item);item.IsSelected=page.Id==document.ActivePageId;
            }
        }
        finally {refreshingPages=false;}
    }
    private void PageSelected(object sender,SelectionChangedEventArgs e)
    {if(!refreshingPages && PagesList.SelectedItem is ListBoxItem {Tag:string id}) SwitchPage(id);}
    private void AddPage(bool duplicate)
    {if(activeTab?.Owner is not null) return;FinishPageInput();CapturePageView();Change(()=>document.AddPage(duplicate));RestorePageView();}
    private void AddPageClick(object sender,RoutedEventArgs e)=>AddPage(false);
    private void RenamePage()
    {
        var dialog=new Window {Title="ページ名",Owner=this,Width=340,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel {Margin=new Thickness(16)};dialog.Content=panel;
        var text=new TextBox {Text=document.ActivePage.Name,MaxLength=200};panel.Children.Add(text);
        var ok=new Button {Content="変更",IsDefault=true,Margin=new Thickness(0,12,0,0)};panel.Children.Add(ok);
        ok.Click+=(_,_)=>{if(!string.IsNullOrWhiteSpace(text.Text)) dialog.DialogResult=true;};dialog.Loaded+=(_,_)=>{text.Focus();text.SelectAll();};
        if(dialog.ShowDialog()==true) Change(()=>document.ActivePage.Name=text.Text.Trim());
    }
    private void PagesPanelClick(object sender,RoutedEventArgs e)
    {
        bool visible=PagesPanelMenu.IsChecked;PagesPanel.Visibility=PagesSplitter.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        PagesColumn.Width=new GridLength(visible?180:0);PagesSplitterColumn.Width=new GridLength(visible?5:0);
    }
    private void PageShortcut(object sender,KeyEventArgs e)
    {
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(activeTab is null || Keyboard.Modifiers!=ModifierKeys.Alt || key is not (Key.PageUp or Key.PageDown)) return;
        int index=document.Pages.IndexOf(document.ActivePage)+(key==Key.PageUp?-1:1);
        if(index>=0 && index<document.Pages.Count) SwitchPage(document.Pages[index].Id);e.Handled=true;
    }
    private ListBoxItem? PageItem(object source)
    {
        for(var node=source as DependencyObject;node is not null;node=VisualTreeHelper.GetParent(node)) if(node is ListBoxItem item) return item;
        return null;
    }
    private void PageDragStart(object sender,MouseButtonEventArgs e) {pageDragOrigin=e.GetPosition(PagesList);draggedPage=PageItem(e.OriginalSource)?.Tag as string;}
    private void PageDragMove(object sender,MouseEventArgs e)
    {
        if(e.LeftButton!=MouseButtonState.Pressed || draggedPage is null) return;
        var delta=e.GetPosition(PagesList)-pageDragOrigin;if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance) return;
        var id=draggedPage;draggedPage=null;DragDrop.DoDragDrop(PagesList,new DataObject("GridSketch.Page",id),DragDropEffects.Move);
    }
    private void PageDragOver(object sender,DragEventArgs e) {e.Effects=e.Data.GetDataPresent("GridSketch.Page")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;}
    private void PageDrop(object sender,DragEventArgs e)
    {
        e.Handled=true;if(e.Data.GetData("GridSketch.Page") is not string id || !document.Pages.Any(p=>p.Id==id)) return;
        var item=PageItem(e.OriginalSource);int index=item?.Tag is string target?document.Pages.FindIndex(p=>p.Id==target):document.Pages.Count;
        if(item is not null && e.GetPosition(item).Y>item.ActualHeight/2) index++;
        int old=document.Pages.FindIndex(p=>p.Id==id);if(old<index) index--;
        Change(()=>document.MovePage(id,index));
    }
    private void PagePaperProperties(SceneObject node)
    {
        if(activeTab?.Owner is not null) {CanvasSettings(Properties,node,Surface.Renderer!.OutputBounds);return;}
        var common=new CheckBox {Content="共通の用紙設定を使う",IsChecked=document.ActivePage.UseCommonPaper,Margin=new Thickness(0,4,0,8)};
        Properties.Children.Add(common);
        common.Click+=(_,_)=>Change(()=>{document.EnsureCommonPaper();document.ActivePage.UseCommonPaper=common.IsChecked==true;document.UpdateCommonPaper(document.CommonPaper!);});
        if(document.ActivePage.UseCommonPaper)
        {
            var button=new Button {Content="共通の用紙設定…"};button.Click+=CommonPaperClick;Properties.Children.Add(button);
        }
        else CanvasSettings(Properties,node,Surface.Renderer!.OutputBounds);
    }
    private void CommonPaperClick(object sender,RoutedEventArgs e)
    {
        if(activeTab?.Owner is not null) return;
        CommitPropertyEdit();
        var draft=new SceneObject {Kind=ObjectKind.Canvas};SceneDocument.CopyPaper(document.CommonPaper??document.Canvas,draft);
        var dialog=new Window {Title="共通の用紙設定",Owner=this,Width=440,Height=650,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel {Margin=new Thickness(16)};dialog.Content=root;
        var ok=new Button {Content="適用",IsDefault=true};DockPanel.SetDock(ok,Dock.Bottom);root.Children.Add(ok);
        var panel=new StackPanel();root.Children.Add(new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var apply=CanvasSettings(panel,draft,Surface.Renderer!.OutputBounds);
        ok.Click+=(_,_)=>Try(()=>{apply();new SceneDocument {Canvas=draft}.Validate();dialog.DialogResult=true;});
        if(dialog.ShowDialog()==true) Change(()=>{document.EnsureCommonPaper();document.UpdateCommonPaper(draft);});
    }
}
