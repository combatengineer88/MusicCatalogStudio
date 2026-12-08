using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CatalogSuite.Help;

internal sealed record HelpTopic(string Id,string Title,string Feature,string Keywords,string Body,string Related);
internal static class HelpCenter {
 public static void Show(Window owner,string app,string repo,string current,Action<string>? navigate,HelpTopic[] topics,string[] steps,bool dark=true){
  var bg=Brush(dark?"#101827":"#EFF3FA");var panel=Brush(dark?"#1B2739":"#FFFFFF");var ink=Brush(dark?"#E5EDFA":"#17243A");var muted=Brush(dark?"#A9BBD5":"#51647E");var accent=Brush("#4263EB");
  var w=new Window{Owner=owner,Title=app+" — Help Center & User Manual",Icon=owner.Icon,Width=1000,Height=720,MinWidth=700,MinHeight=450,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=bg,Foreground=ink,FontFamily=new FontFamily("Segoe UI"),FontSize=14};
  var root=new DockPanel{Margin=new Thickness(18)};w.Content=root;
  TextBlock Text(string s,double size=14,bool bold=false)=>new(){Text=s,FontSize=size,Foreground=ink,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,8)};
  Button Btn(string s,Action action){var b=new Button{Content=s,Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,0,8,6),Background=accent,Foreground=Brush("#FFFFFF"),BorderThickness=new Thickness(0)};b.Click+=(_,_)=>action();return b;}
  var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
  head.Children.Add(Text("Help Center & User Manual",28,true));head.Children.Add(Text(app+"  •  Offline guide  •  F1 opens help"));
  var search=new TextBox{Margin=new Thickness(0,5,0,12),Padding=new Thickness(9),Background=panel,Foreground=ink,BorderBrush=muted,ToolTip="Search titles, instructions, keywords or button names"};head.Children.Add(Text("Search the manual (e.g. scan, metadata, update)"));head.Children.Add(search);
  var cols=new Grid();cols.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(255)});cols.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});root.Children.Add(cols);
  var nav=new ListBox{Background=panel,Foreground=ink,BorderThickness=new Thickness(0),Margin=new Thickness(0,0,12,0),DisplayMemberPath="Title"};cols.Children.Add(nav);
  var article=new StackPanel{Margin=new Thickness(18)};var scroll=new ScrollViewer{Content=article,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};var surface=new Border{Background=panel,CornerRadius=new CornerRadius(8),Child=scroll};Grid.SetColumn(surface,1);cols.Children.Add(surface);
  var store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),repo,"help-progress.json");
  HashSet<string> done=new(StringComparer.Ordinal);try{if(File.Exists(store))done=JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(store))??new();}catch{}
  var history=new List<string>();int pos=-1;bool changing=false;
  HelpTopic? shown=null;
  void Open(string id,bool record=true){var t=topics.FirstOrDefault(x=>x.Id==id);if(t==null)return;if(record&&(pos<0||history[pos]!=id)){if(pos+1<history.Count)history.RemoveRange(pos+1,history.Count-pos-1);history.Add(id);pos=history.Count-1;}
   shown=t;changing=true;nav.SelectedItem=nav.Items.Contains(t)?t:null;changing=false;
   article.Children.Clear();var commands=new WrapPanel();article.Children.Add(commands);
   var back=Btn("Back",()=>{if(pos>0)Open(history[--pos],false);});back.IsEnabled=pos>0;commands.Children.Add(back);
   var forward=Btn("Forward",()=>{if(pos+1<history.Count)Open(history[++pos],false);});forward.IsEnabled=pos+1<history.Count;commands.Children.Add(forward);
   commands.Children.Add(Btn("Home",()=>{search.Text="";Open("start");}));
   commands.Children.Add(Btn("Copy instructions",()=>{try{Clipboard.SetText(t.Title+Environment.NewLine+t.Body);}catch{}}));
   article.Children.Add(Text(t.Title,25,true));
   if(!string.IsNullOrWhiteSpace(t.Feature)&&navigate!=null){var go=Btn("Go to "+t.Feature,()=>{w.Close();navigate(t.Feature);});article.Children.Add(go);}
   var lines=t.Body.Split('\n',StringSplitOptions.RemoveEmptyEntries);for(int i=0;i<lines.Length;i++){article.Children.Add(Text((i+1)+".  "+lines[i]));}
   if(t.Id=="start"){article.Children.Add(Text("Your setup checklist",19,true));var count=Text("",13);article.Children.Add(count);void Count()=>count.Text=steps.Count(s=>done.Contains(s))+" of "+steps.Length+" tasks completed";Count();
    foreach(var step in steps){var cb=new CheckBox{Content=Text(step),Foreground=ink,IsChecked=done.Contains(step),Margin=new Thickness(0,4,0,4)};cb.Checked+=(_,_)=>Save(step,true);cb.Unchecked+=(_,_)=>Save(step,false);article.Children.Add(cb);}
    void Save(string step,bool value){if(value)done.Add(step);else done.Remove(step);Count();try{Directory.CreateDirectory(Path.GetDirectoryName(store)!);File.WriteAllText(store,JsonSerializer.Serialize(done));}catch{count.Text+=" • progress could not be saved";}}
   }
   var related=t.Related.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(id=>topics.FirstOrDefault(x=>x.Id==id)).Where(x=>x!=null).ToList();
   if(related.Count>0){article.Children.Add(Text("Related topics",19,true));foreach(var other in related){var link=Btn(other!.Title,()=>Open(other.Id));link.HorizontalAlignment=HorizontalAlignment.Left;article.Children.Add(link);}}
   scroll.ScrollToTop();
  }
  void Filter(){var words=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);var found=topics.Where(t=>words.All(word=>(t.Title+" "+t.Keywords+" "+t.Body+" "+t.Feature).Contains(word,StringComparison.OrdinalIgnoreCase))).ToArray();changing=true;nav.ItemsSource=found;changing=false;if(found.Length==0){article.Children.Clear();article.Children.Add(Text("No matching topics",22,true));article.Children.Add(Text("Try fewer words or a different feature name."));return;}if(shown!=null&&found.Contains(shown)){changing=true;nav.SelectedItem=shown;changing=false;Open(shown.Id,false);}else Open(found[0].Id);}
  nav.SelectionChanged+=(_,_)=>{if(!changing&&nav.SelectedItem is HelpTopic t)Open(t.Id);};search.TextChanged+=(_,_)=>Filter();
  w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){w.Close();e.Handled=true;}else if(e.Key==Key.F&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){search.Focus();search.SelectAll();e.Handled=true;}};
  nav.ItemsSource=topics;var initial=topics.FirstOrDefault(t=>t.Feature==current)?.Id??"start";Open(initial);w.ShowDialog();
 }
 static SolidColorBrush Brush(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
}
