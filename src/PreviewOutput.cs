// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

namespace ImageNdi {
public partial class MainWindow {
 Playout previewOutput;int previewW,previewH,previewFps;string previewSourceName,activeProgramSourceName,previewStartError,programStartError;
 readonly Button previewStart=new Button{Name="PreviewStartStop",Text="Avvia Preview",AutoSize=true};
 readonly TextBox previewChannelName=new TextBox{Name="PreviewChannelName",MaxLength=128};
 readonly Label programLamp=new Label{Name="ProgramEnabledStatus",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
 readonly Label previewLamp=new Label{Name="PreviewEnabledStatus",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
 readonly Label programSource=new Label{Name="ProgramSourceName",Dock=DockStyle.Fill,AutoEllipsis=true};
 readonly Label previewOutputStatus=new Label{Name="PreviewNdiStatus",Text="Nome flusso: spento",AutoSize=true};
 void InitializePreviewOutput(FlowLayoutPanel top){
  previewChannelName.Text=settings.PreviewChannelName;previewChannelName.TextChanged+=delegate{settings.PreviewChannelName=previewChannelName.Text;RefreshOutputIndicators();};previewChannelName.Leave+=delegate{Save();};
  top.Controls.Remove(start);start.Name="ProgramStartStop";previewOutputStatus.AutoSize=false;previewOutputStatus.Dock=DockStyle.Fill;previewOutputStatus.AutoEllipsis=true;
  var sections=new TableLayoutPanel{Name="OutputSections",Dock=DockStyle.Top,Height=116,ColumnCount=2,RowCount=1};sections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));sections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));sections.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  sections.Controls.Add(OutputSection("Program",start,programLamp,programSource,channelName),0,0);sections.Controls.Add(OutputSection("Preview",previewStart,previewLamp,previewOutputStatus,previewChannelName),1,0);
  var header=new Panel{Dock=DockStyle.Top,Height=top.Height+sections.Height};Controls.Remove(top);top.Dock=DockStyle.Fill;header.Controls.Add(top);header.Controls.Add(sections);Controls.Add(header);
  previewStart.Click+=delegate{try{previewStartError=null;if(previewOutput==null)StartPreviewOutput();else StopPreviewOutput();}catch(Exception e){previewStartError=e.Message;SetOutputControlLock();}RefreshOutputIndicators();};
  channelName.TextChanged+=delegate{RefreshOutputIndicators();};RefreshOutputIndicators();
 }
 static GroupBox OutputSection(string title,Button button,Label lamp,Label source,TextBox name){var group=new GroupBox{Name=title+"OutputSection",Text=title,Dock=DockStyle.Fill,Padding=new Padding(8,5,8,5)};var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3};content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));content.RowStyles.Add(new RowStyle(SizeType.Absolute,32));content.RowStyles.Add(new RowStyle(SizeType.Absolute,26));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));button.Dock=DockStyle.Fill;name.Dock=DockStyle.Fill;content.Controls.Add(button,0,0);content.Controls.Add(lamp,1,0);content.Controls.Add(new Label{Text="Nome flusso NDI",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,1);content.Controls.Add(name,1,1);content.Controls.Add(source,0,2);content.SetColumnSpan(source,2);group.Controls.Add(content);return group;}
 static void OutputLamp(Label label,Playout stream,string startError){string error=stream==null?startError:stream.Error;label.Text=error!=null?"● ERRORE":stream==null?"● SPENTO":stream.Frames==0?"● AVVIO":"● ACCESO";label.ForeColor=error!=null?Color.Firebrick:stream==null?Color.DimGray:stream.Frames==0?Color.DarkOrange:Color.ForestGreen;}
 void RefreshOutputIndicators(){UpdateProgramSurface();ApplyMonitorFrameColors();SetMonitorBorder(program,output,Color.Red);SetMonitorBorder(preview,previewOutput,Color.LimeGreen);OutputLamp(programLamp,output,programStartError);OutputLamp(previewLamp,previewOutput,previewStartError);start.Text=output==null?"Avvia flusso NDI":"Arresta flusso NDI";previewStart.Text=previewOutput==null?"Avvia flusso NDI":"Arresta flusso NDI";programSource.Text=programStartError!=null&&output==null?programStartError:"Nome flusso: "+(output!=null?activeProgramSourceName??channelName.Text:channelName.Text);if(previewOutput!=null)previewOutputStatus.Text=previewOutput.Error??("Nome flusso: "+previewSourceName);else previewOutputStatus.Text=previewStartError??("Nome flusso: "+previewChannelName.Text);}
 static void SetMonitorBorder(PreviewCanvas canvas,Playout stream,Color active){Color color=stream!=null&&stream.Error==null?Color.Transparent:active;if(canvas.BorderColor!=color){canvas.BorderColor=color;canvas.Invalidate();}}
 void SetOutputControlLock(){UpdateThumbnailActivity();bool free=output==null&&previewOutput==null;width.Enabled=height.Enabled=fps.Enabled=free;if(resolutionPresets!=null)foreach(var preset in resolutionPresets)preset.Enabled=free;channelName.Enabled=output==null;previewChannelName.Enabled=previewOutput==null;RefreshOutputIndicators();}
 void StartPreviewOutput(){
  previewSourceName=NdiChannel.Validate(previewChannelName.Text);if(output!=null&&String.Equals(previewSourceName,activeProgramSourceName??channelName.Text,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Il nome Preview coincide con il Program attivo.");previewChannelName.Text=previewSourceName;Save();previewW=FrameWidth;previewH=FrameHeight;previewFps=output==null?(int)fps.Committed:activeProgramFps;
  if(previewW%2!=0)throw new ArgumentException("La larghezza deve essere pari.");
  previewOutput=new Playout(new NdiSender(previewSourceName),previewW,previewH,previewFps);SetOutputControlLock();PublishPreview();previewOutputStatus.Text="Nome flusso: "+previewSourceName;
 }
 void StopPreviewOutput(){bool running=previewOutput!=null,clean=true;if(running){clean=previewOutput.StopTransparent();previewOutput=null;}previewOutputStatus.Text="Nome flusso: "+previewChannelName.Text;SetOutputControlLock();if(output==null)configNotice.Text="";if(running&&!Disposing&&!IsDisposed)RefreshPlacementForActiveFormat();if(!clean)status.Text="Preview arrestato: errore durante il clear finale";}
 void RefreshPlacementForActiveFormat(){Placement placement;if(selected==null||!settings.Images.TryGetValue(selected,out placement))placement=new Placement();ApplyPlacement(placement,false);}
 void PublishPreview(){if(previewOutput==null)return;byte[] frame=pending;if(frame==null||frame.Length!=previewW*previewH*4)frame=new byte[previewW*previewH*4];if(selectionVideo!=null)previewOutput.CueSource(new BorrowedFrames(selectionVideo),frame,0,selected);else previewOutput.Cue(frame,0,selected);}
 void CheckPreviewOutput(){RefreshOutputIndicators();}
 void ClearProgramWithFade(bool cut){preview.CancelInteraction();if(output==null){status.Text="Programma NDI arrestato.";return;}if(output.Error!=null){status.Text="Invio fermo: arresta e riavvia NDI.";return;}if(!cut&&output.Clearing)return;double milliseconds=cut?0:(double)escClearFade.Value;output.Cue(new byte[outW*outH*4],milliseconds/1000);status.Text=cut?"Doppio ESC: Programma trasparente (cut)":"ESC: clear in dissolvenza ("+milliseconds+" ms)";}
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(mainMenuActive)return base.ProcessCmdKey(ref msg,keyData);if(keyData==Keys.Escape&&!(KeyboardFocus(this) is TextBoxBase)&&!(KeyboardFocus(this) is UpDownBase)&&!(KeyboardFocus(this)!=null&&KeyboardFocus(this).Parent is UpDownBase)){ResetNumberRecall();bool repeat=(msg.LParam.ToInt64()&(1L<<30))!=0;var action=escapeGesture.Press(escapeClock.ElapsedMilliseconds,repeat);if(action!=EscapeAction.None)ClearProgramWithFade(action==EscapeAction.Cut);return true;}var focused=KeyboardFocus(this);if(CommitVideoCueOnEnter(keyData,focused))return true;if(keyData==(Keys.Control|Keys.A)&&!(focused is TextBoxBase)&&!(focused is ComboBox)&&!(focused is UpDownBase)&&!(focused!=null&&focused.Parent is UpDownBase)){files.SelectAllVisible();return true;}if(TryProcessRecallKey(keyData,focused,(msg.LParam.ToInt64()&(1L<<30))!=0))return true;return base.ProcessCmdKey(ref msg,keyData);}
}

internal sealed class MonitorRateLabel : Label {
 readonly FrameRateSample ndi=new FrameRateSample();
 readonly FrameRateSample mov=new FrameRateSample();

 internal MonitorRateLabel(string name){
  Name=name;AutoEllipsis=true;TextAlign=ContentAlignment.MiddleRight;
  AccessibleName="Fotogrammi al secondo misurati";
  AccessibleDescription="NDI: fotogrammi inviati dal mittente locale. MOV: fotogrammi prodotti dal decoder durante la riproduzione.";
 }

 internal void Update(Playout stream,VideoSession video,long now){
  bool sending=stream!=null&&stream.Error==null;
  bool playing=video!=null&&!video.Paused&&!video.Ended&&video.Error==null;
  string sent=ndi.Update(sending?stream:null,sending?Interlocked.Read(ref stream.Frames):0,now);
  string decoded=mov.Update(playing?video:null,playing?Interlocked.Read(ref video.DecodedFrames):0,now);
  string rates=(sent==null?"":"NDI "+sent)+(decoded==null?"":(sent==null?"":" · ")+"MOV "+decoded);
  Text=rates.Length==0?"":rates+" fps";
  Visible=rates.Length!=0;
 }
}

internal sealed class FrameRateSample {
 object source;
 long start,frames;
 string value;

 internal string Update(object current,long count,long now){
  if(!Object.ReferenceEquals(source,current)){
   source=current;
   start=now;
   frames=count;
   value=current==null?null:"…";
  }else if(current!=null&&now-start>=Stopwatch.Frequency){
   value=((count-frames)*(double)Stopwatch.Frequency/(now-start)).ToString("0.0");
   start=now;
   frames=count;
  }
  return value;
 }
}
}
