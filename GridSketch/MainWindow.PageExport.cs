using System.Windows;
using System.Windows.Controls;

namespace GridSketch;

public partial class MainWindow
{
    private IReadOnlyList<string>? ChooseExportPages()
    {
        if(document.Pages.Count==1) return [document.ActivePageId];
        var dialog=new Window {Title="出力するページ",Owner=this,Width=360,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel {Margin=new Thickness(20)};dialog.Content=panel;
        var all=new RadioButton {Content=$"すべて（{document.Pages.Count}ページ）",IsChecked=true,Margin=new Thickness(0,4,0,4)};
        var current=new RadioButton {Content=$"現在のページ（{document.Pages.IndexOf(document.ActivePage)+1}）",Margin=new Thickness(0,4,0,4)};
        var selected=new RadioButton {Content="指定範囲",Margin=new Thickness(0,4,0,4)};
        var range=new TextBox {Text="1-"+document.Pages.Count,IsEnabled=false,ToolTip="例：1-3,5"};
        selected.Checked+=(_,_)=>range.IsEnabled=true;selected.Unchecked+=(_,_)=>range.IsEnabled=false;
        panel.Children.Add(all);panel.Children.Add(current);panel.Children.Add(selected);panel.Children.Add(range);
        var actions=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        var cancel=new Button {Content="キャンセル",IsCancel=true};var ok=new Button {Content="次へ",IsDefault=true};actions.Children.Add(cancel);actions.Children.Add(ok);panel.Children.Add(actions);
        IReadOnlyList<string>? result=null;
        ok.Click+=(_,_)=>Try(()=>{result=all.IsChecked==true?document.Pages.Select(p=>p.Id).ToList():current.IsChecked==true?[document.ActivePageId]:document.PageRange(range.Text);dialog.DialogResult=true;});
        return dialog.ShowDialog()==true?result:null;
    }
}
