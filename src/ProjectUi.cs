// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ImageNdi {
public partial class MainWindow {
 List<string> catalog=new List<string>(); SplitContainer listSplit;
 readonly BlockListBox blockList=new BlockListBox{Name="PlaylistBlocks",Dock=DockStyle.Fill,AllowDrop=true};
 readonly TextBox search=new TextBox{Name="ImageSearch",Width=210};
 readonly Button clearSearch=new Button{Name="ClearSearch",Text="×",AutoSize=true};
 void UpdateSearchIndicator(){bool active=!String.IsNullOrWhiteSpace(search.Text);bool dark=darkMode!=null&&darkMode.Checked;clearSearch.UseVisualStyleBackColor=false;clearSearch.BackColor=active?Color.FromArgb(190,0,0):(dark?Color.FromArgb(38,40,44):SystemColors.Control);clearSearch.ForeColor=active?Color.White:(dark?Color.Gainsboro:SystemColors.ControlText);}
 readonly Label onAirLabel=new Label{Name="OnAirStatus",AutoSize=true,ForeColor=Color.Firebrick,MaximumSize=new Size(800,40)};
 readonly Label configNotice=new Label{AutoSize=true,ForeColor=Color.DarkOrange};
 bool loadingProject,refreshingBlocks;string projectPath,savedFingerprint,blockDragId;Point blockDragOrigin;
 PlaylistBlock ActiveBlock {get{return settings.Blocks.Find(b=>b.Id==settings.ActiveBlockId);}}
 void CaptureProjectControls(){if(loadingProject)return;settings.OutputWidth=(int)width.Committed;settings.OutputHeight=(int)height.Committed;settings.OutputFps=(int)fps.Committed;settings.ChannelName=channelName.Text;settings.PreviewChannelName=previewChannelName.Text;settings.Dissolve=dissolve.Checked;settings.Swap=swap.Checked;settings.FadeMs=(int)fade.Value;settings.EscClearMs=(int)escClearFade.Value;}
 void UpdateProjectTitle(){if(savedFingerprint==null)return;Text="NDIPlayer — "+AppVersion.Value+" · "+(projectPath==null?"Progetto locale":Path.GetFileName(projectPath))+(ProjectStore.Fingerprint(settings)==savedFingerprint?"":" *");}
 void InitializeProjects(FlowLayoutPanel top,Control sidebar){
  top.Height=112;
  top.Controls.Add(configNotice);top.Controls.Add(onAirLabel);
  var side=listSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,Height=600,SplitterDistance=260,Panel1MinSize=156,Panel2MinSize=160,SplitterWidth=10,BackColor=Color.Black};sidebar.Controls.Remove(files);sidebar.Controls.Add(side);
  sidebar.Padding=new Padding(0,6,0,0);sidebar.BackColor=Color.Black;var blocks=new Panel{Dock=DockStyle.Fill};var blockArea=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};blockArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));blockArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));blockArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));blockArea.RowStyles.Add(new RowStyle(SizeType.Percent,100));var tools=new FlowLayoutPanel{Name="BlockCommands",Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty,WrapContents=true};
  AddButton(tools,"Nuovo blocco",delegate{string name=AskText("Nuovo blocco","Nome del blocco","");if(name==null)return;try{var b=ProjectStore.AddBlock(settings,name);settings.ActiveBlockId=b.Id;RefreshBlocks();RefreshVisible();Save();}catch(Exception e){MessageBox.Show(e.Message);}});
  AddButton(tools,"Rinomina",delegate{var b=ActiveBlock;if(b==null)return;string name=AskText("Rinomina blocco","Nome",b.Name);if(String.IsNullOrWhiteSpace(name))return;b.Name=name.Trim();RefreshBlocks();Save();});
  AddButton(tools,"Elimina blocco",delegate{var b=ActiveBlock;if(b==null)return;if(MessageBox.Show("Rimuovere il blocco «"+b.Name+"»? I media originali restano sul disco.","Blocco",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;settings.Blocks.Remove(b);settings.ActiveBlockId=null;RefreshBlocks();RefreshVisible();Save();});
  AddButton(tools,"Blocco ↑",delegate{MoveBlock(-1);});AddButton(tools,"Blocco ↓",delegate{MoveBlock(1);});
  blockArea.Controls.Add(tools,0,0);
  var find=new FlowLayoutPanel{Name="LibrarySearch",Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty,WrapContents=false};find.Controls.Add(new Label{Text="Cerca",AutoSize=true,Margin=new Padding(3,7,0,0)});find.Controls.Add(search);clearSearch.Click+=delegate{search.Clear();};find.Controls.Add(clearSearch);blockArea.Controls.Add(find,0,1);var blockListHost=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};blockListHost.Controls.Add(blockList);var blockScroll=new LibraryScrollBar(blockList);blockListHost.Controls.Add(blockScroll);blockScroll.BringToFront();blockArea.Controls.Add(blockListHost,0,2);blocks.Controls.Add(blockArea);side.Panel1.Controls.Add(blocks);
  files.Dock=DockStyle.Fill;side.Panel2.Controls.Add(files);var number=InitializeKeyboardRecall() as FlowLayoutPanel;if(number!=null){number.Dock=DockStyle.None;number.AutoScroll=false;number.AutoSize=true;number.AutoSizeMode=AutoSizeMode.GrowAndShrink;number.WrapContents=false;number.Margin=new Padding(5,3,5,0);while(number.Controls.Count>0){var child=number.Controls[0];number.Controls.Remove(child);files.Toolbar.Controls.Add(child);}number.Dispose();}AddButton(files.Toolbar,"Media ↑",delegate{MovePhotos(-1);});AddButton(files.Toolbar,"Media ↓",delegate{MovePhotos(1);});AddButton(files.Toolbar,"Aggiungi media…",delegate{var paths=files.SelectedPaths;if(paths.Count==0){status.Text="Seleziona uno o più media (Ctrl / Maiusc).";return;}var target=ChooseBlock();if(target==null)return;ProjectStore.AddFiles(target,paths);RefreshBlocks();RefreshVisible();Save();});AddButton(files.Toolbar,"Rimuovi media",delegate{var b=ActiveBlock;if(b==null){status.Text="Scegli un blocco per rimuovere un media dalla playlist.";return;}var selectedPaths=new HashSet<string>(files.SelectedPaths,StringComparer.OrdinalIgnoreCase);b.Files.RemoveAll(selectedPaths.Contains);foreach(var path in selectedPaths)b.Numbers.Remove(path);RefreshBlocks();RefreshVisible();Save();});
  blockList.SelectedIndexChanged+=delegate{if(refreshingBlocks)return;var b=blockList.SelectedItem as PlaylistBlock;settings.ActiveBlockId=b!=null?b.Id:blockList.SelectedIndex==1?ProjectStore.CurrentFolderId:null;RefreshVisible();Save();};
  search.TextChanged+=delegate{UpdateSearchIndicator();if(!loadingProject)RefreshVisible();};
  blockList.MouseDown+=delegate(object sender,MouseEventArgs e){blockDragOrigin=e.Location;int at=blockList.IndexFromPoint(e.Location);var block=at<0?null:blockList.Items[at] as PlaylistBlock;blockDragId=block==null?null:block.Id;};
  blockList.MouseMove+=delegate(object sender,MouseEventArgs e){if(e.Button!=MouseButtons.Left||blockDragId==null||Math.Abs(e.X-blockDragOrigin.X)+Math.Abs(e.Y-blockDragOrigin.Y)<8)return;string id=blockDragId;blockDragId=null;blockList.DoDragDrop(new DataObject("NDIPlayer.Block",id),DragDropEffects.Move);};
  blockList.DragEnter+=delegate(object sender,DragEventArgs e){e.Effect=e.Data.GetDataPresent("NDIPlayer.Block")?DragDropEffects.Move:e.Data.GetDataPresent("NDIPlayer.Images")?DragDropEffects.Copy:DragDropEffects.None;};
  blockList.DragDrop+=delegate(object sender,DragEventArgs e){var point=blockList.PointToClient(new Point(e.X,e.Y));int index=blockList.IndexFromPoint(point);var target=index<0?null:blockList.Items[index] as PlaylistBlock;if(target==null)return;if(e.Data.GetDataPresent("NDIPlayer.Block")){var moving=settings.Blocks.Find(b=>b.Id==(string)e.Data.GetData("NDIPlayer.Block"));if(moving==null||moving==target)return;var rect=blockList.GetItemRectangle(index);bool after=point.Y>rect.Top+rect.Height/2;settings.Blocks.Remove(moving);settings.Blocks.Insert(settings.Blocks.IndexOf(target)+(after?1:0),moving);}else if(e.Data.GetDataPresent("NDIPlayer.Images"))ProjectStore.AddFiles(target,(string[])e.Data.GetData("NDIPlayer.Images"));RefreshBlocks();RefreshVisible();Save();};
  files.DropRequested+=delegate(object sender,LibraryDropEventArgs e){if(files.Sorted){status.Text="Torna a Ordine manuale prima di riordinare i media.";return;}var b=ActiveBlock;if(b==null){status.Text="Scegli un blocco per riordinare i media.";return;}ProjectStore.AddFiles(b,e.Paths);ProjectStore.MoveFiles(b,e.Paths,e.Before);RefreshBlocks();RefreshVisible();Save();};
  InitializeLibraryActions();RefreshBlocks();savedFingerprint=ProjectStore.Fingerprint(settings);UpdateProjectTitle();onAirLabel.Text="nessun media";
 }
 bool IsCurrentFolder {get{return settings.ActiveBlockId==ProjectStore.CurrentFolderId;}}
 IEnumerable<string> CurrentFolderMedia(){
  if(String.IsNullOrEmpty(settings.Root))return Enumerable.Empty<string>();
  string root=Path.GetFullPath(settings.Root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
  var originals=new HashSet<string>(catalog.Where(path=>String.Equals(
   Path.GetDirectoryName(Path.GetFullPath(path)).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar),
   root,StringComparison.OrdinalIgnoreCase)),StringComparer.OrdinalIgnoreCase);
  return originals.Concat(settings.AssetCopies.Where(copy=>originals.Contains(copy.Value.Source)).Select(copy=>copy.Key));
 }
 void RefreshBlocks(){refreshingBlocks=true;try{blockList.Items.Clear();blockList.Items.Add("Tutta la libreria");blockList.Items.Add("Cartella corrente ("+CurrentFolderMedia().Count()+")");int selectedIndex=IsCurrentFolder?1:0;foreach(var b in settings.Blocks){blockList.Items.Add(b);if(b.Id==settings.ActiveBlockId)selectedIndex=blockList.Items.Count-1;}blockList.SelectedIndex=selectedIndex;}finally{refreshingBlocks=false;}}
 void RefreshVisible(){var all=(IsCurrentFolder?CurrentFolderMedia():AllAssetKeys()).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(SourcePath,StringComparer.OrdinalIgnoreCase);if(!recallingNumber)ResetNumberRecall();files.SetNumbers(ImageNumbers.Scope(settings));files.SetFiles(ProjectStore.Visible(settings,all,settings.ActiveBlockId,search.Text).Where(p=>Library.Displayable(SourcePath(p))).ToList());}
 void SwapPreview(string path){if(String.IsNullOrEmpty(path)||String.Equals(path,selected,StringComparison.OrdinalIgnoreCase))return;if(!AllAssetKeys().Any(p=>String.Equals(p,path,StringComparison.OrdinalIgnoreCase))||!File.Exists(SourcePath(path)))return;if(files.SelectPath(path))return;settings.ActiveBlockId=null;search.Clear();RefreshBlocks();RefreshVisible();files.SelectPath(path);Save();}
 void MoveBlock(int direction){var b=ActiveBlock;if(b==null)return;int old=settings.Blocks.IndexOf(b),next=old+direction;if(next<0||next>=settings.Blocks.Count)return;settings.Blocks.RemoveAt(old);settings.Blocks.Insert(next,b);RefreshBlocks();Save();}
 void MovePhotos(int direction){if(files.Sorted){status.Text="Torna a Ordine manuale prima di riordinare i media.";return;}var b=ActiveBlock;if(b==null)return;var selectedSet=new HashSet<string>(files.SelectedPaths,StringComparer.OrdinalIgnoreCase);if(direction<0){for(int i=1;i<b.Files.Count;i++)if(selectedSet.Contains(b.Files[i])&&!selectedSet.Contains(b.Files[i-1])){string p=b.Files[i];b.Files[i]=b.Files[i-1];b.Files[i-1]=p;}}else{for(int i=b.Files.Count-2;i>=0;i--)if(selectedSet.Contains(b.Files[i])&&!selectedSet.Contains(b.Files[i+1])){string p=b.Files[i];b.Files[i]=b.Files[i+1];b.Files[i+1]=p;}}RefreshVisible();files.SelectPaths(selectedSet);Save();}
 PlaylistBlock ChooseBlock(){if(settings.Blocks.Count==0){string name=AskText("Nuovo blocco","Nome del blocco","");if(String.IsNullOrWhiteSpace(name))return null;return ProjectStore.AddBlock(settings,name);}using(var dialog=new Form{Text="Aggiungi i media al blocco",Width=390,Height=155,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){var list=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};foreach(var b in settings.Blocks)list.Items.Add(b);list.SelectedIndex=ActiveBlock==null?0:settings.Blocks.IndexOf(ActiveBlock);var ok=new Button{Text="Aggiungi",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};dialog.Controls.Add(list);dialog.Controls.Add(ok);dialog.AcceptButton=ok;return dialog.ShowDialog(this)==DialogResult.OK?list.SelectedItem as PlaylistBlock:null;}}
 string AskText(string title,string caption,string value){using(var dialog=new Form{Text=title,Width=400,Height=155,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){var label=new Label{Text=caption,Dock=DockStyle.Top};var input=new TextBox{Text=value,Dock=DockStyle.Top,MaxLength=100};var row=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=35};var ok=new Button{Text="OK",DialogResult=DialogResult.OK};var cancel=new Button{Text="Annulla",DialogResult=DialogResult.Cancel};row.Controls.Add(ok);row.Controls.Add(cancel);dialog.Controls.Add(input);dialog.Controls.Add(label);dialog.Controls.Add(row);dialog.AcceptButton=ok;dialog.CancelButton=cancel;return dialog.ShowDialog(this)==DialogResult.OK?input.Text:null;}}
 bool WriteProject(bool choose){
  CaptureProjectControls();
  string path=projectPath;
  bool missingFolder=false;
  try{
   CaptureProjectLayout();
   if(!choose&&path!=null){
    try{ProjectStore.Write(path,settings);}
    catch(DirectoryNotFoundException){missingFolder=true;}
    catch(DriveNotFoundException){missingFolder=true;}
   }
   if(choose||path==null||missingFolder){
    using(var dialog=new SaveFileDialog{Filter="Progetto NDIPlayer|*.ndiproj",DefaultExt="ndiproj",FileName=path==null?"Spettacolo.ndiproj":Path.GetFileName(path),RestoreDirectory=true}){
     if(missingFolder){
      dialog.Title="Cartella del progetto non disponibile - Salva con nome";
      string parent=Path.GetDirectoryName(Path.GetDirectoryName(path));
      if(Directory.Exists(settings.Root))dialog.InitialDirectory=settings.Root;
      else if(Directory.Exists(parent))dialog.InitialDirectory=parent;
      else dialog.InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
     }
     if(dialog.ShowDialog(this)!=DialogResult.OK)return false;
     path=dialog.FileName;
    }
    ProjectStore.Write(path,settings);
   }
   bool renamed=!String.Equals(projectPath,path,StringComparison.OrdinalIgnoreCase);
   projectPath=path;
   if(renamed)UpdateThumbnailLibrary();
   SaveWindowPreferences();savedFingerprint=ProjectStore.Fingerprint(settings);UpdateProjectTitle();
   status.Text="Progetto salvato: "+Path.GetFileName(path);return true;
  }catch(Exception e){MessageBox.Show(this,e.Message,"Progetto non salvato");return false;}
 }
 void OpenProject(){
  if(!ConfirmProjectChange())return;
  using(var dialog=new OpenFileDialog{Filter="Progetto NDIPlayer|*.ndiproj|JSON|*.json"}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   try{ApplyProject(ProjectStore.Read(dialog.FileName),dialog.FileName);}
   catch(Exception error){MessageBox.Show(this,error.Message,"Progetto non caricato");}
  }
 }
 bool RestoreLastProject(){string path=windowPreferences==null?null:windowPreferences.LastProjectPath;if(String.IsNullOrWhiteSpace(path))return false;try{ApplyProject(ProjectStore.Read(path),path);status.Text="Ultimo progetto ricaricato: "+Path.GetFileName(path);return true;}catch(Exception e){Scan();status.Text="Ultimo progetto non ricaricato: "+e.Message;return true;}}
 bool ConfirmProjectChange(bool closing=false){
  CaptureProjectControls();
  bool changed=savedFingerprint!=null&&ProjectStore.Fingerprint(settings)!=savedFingerprint;
  if(!changed)return !closing||MessageBox.Show(this,"Sei sicuro di voler chiudere NDIPlayer?","Chiudi NDIPlayer",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
  string question=closing?"Salvare le modifiche al progetto prima di chiudere NDIPlayer?\r\n\r\nSì per salvare e chiudere. No per chiudere senza salvare.":"Salvare le modifiche al progetto prima di continuare?";
  var answer=MessageBox.Show(this,question,closing?"Chiudi NDIPlayer":"Progetto modificato",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
  return answer==DialogResult.No||(answer==DialogResult.Yes&&WriteProject(false));
 }
 void ApplyProject(Settings data,string path){
  ProjectStore.Normalize(data);preview.CancelInteraction();loadingProject=true;
  try{settings=data;projectPath=path;width.Value=data.OutputWidth;height.Value=data.OutputHeight;fps.Value=data.OutputFps;fade.Value=Math.Max(0,Math.Min(10000,data.FadeMs));dissolve.Checked=data.Dissolve;swap.Checked=data.Swap;escClearFade.Value=Math.Max(1,Math.Min(60000,data.EscClearMs));channelName.Text=data.ChannelName;previewChannelName.Text=data.PreviewChannelName;files.SetPreferences(data.Thumbnails,data.ThumbnailSize);search.Clear();RefreshBlocks();Scan();}finally{loadingProject=false;}
  RestoreProjectLayout(data);ApplyCompanionSettings();AudioProjectChanged();LoadCountdownEditor();CaptureProjectControls();savedFingerprint=ProjectStore.Fingerprint(settings);Save();SaveWindowPreferences();UpdateProjectTitle();
  configNotice.Text=output==null?"":"Formato / nome progetto al prossimo avvio NDI";
  status.Text=output==null?"Progetto caricato":"Progetto caricato. La messa in onda corrente continua invariata.";
 }
}
}
