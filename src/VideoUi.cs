// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace ImageNdi {
public partial class MainWindow {
 readonly CheckBox videoLoop=new CheckBox{Name="VideoLoop",Text="Loop video",AutoSize=true,Enabled=false};
 readonly Label videoStatus=new Label{Name="VideoStatus",AutoSize=true};
 readonly VideoTransportBar previewTransport=new VideoTransportBar{Name="PreviewVideoTransport",Dock=DockStyle.Right};readonly VideoTransportBar programTransport=new VideoTransportBar{Name="ProgramVideoTransport",Dock=DockStyle.Right};
 Task<string> previewMetadata;
 VideoSession selectionVideo;long selectionVideoSequence;bool videoPending;DateTime videoDue;
 Task<VideoSession> programPreroll;
 byte[] previewPoster;
 int prerollGeneration;
 void DiscardProgramPreroll(){
  Interlocked.Increment(ref prerollGeneration);
  var task=programPreroll;programPreroll=null;
  if(task!=null)task.ContinueWith(completed=>{
   if(completed.Status==TaskStatus.RanToCompletion){if(completed.Result!=null)completed.Result.Dispose();}
   else if(completed.IsFaulted){var error=completed.Exception;}
  },TaskScheduler.Default);
 }
 void PrepareProgramVideo(){
  DiscardProgramPreroll();
  string path=SourcePath(selected);
  if(output==null||output.Error!=null||previewPoster==null||!VideoTools.IsVideo(path)||pointerEditing||controlClosing)return;
  string asset=selected;
  var cue=CueFor(asset);
  var placement=PlacementNow();
  int width=outW,height=outH,rate=activeProgramFps,generation=prerollGeneration;
  var initial=previewPoster;
  var bus=ProgramAudio;
  double gain=GainFor(asset),speed=SpeedFor(asset);
  programPreroll=Task.Run(()=>{
   if(Volatile.Read(ref prerollGeneration)!=generation)return null;
   return new VideoSession(path,width,height,rate,placement,placement.Loop,initial,bus,gain,speed,
    !cue.AutoStart,cue.InSeconds,cue.OutSeconds,asset,true);
  });
 }
 VideoSession TakeProgramVideo(){
  var task=programPreroll;programPreroll=null;
  VideoSession source=null;
  if(task!=null){
   try{source=task.GetAwaiter().GetResult();}catch(Exception){/* Retry via the normal cue path. */}
   if(source!=null&&source.Error!=null){source.Dispose();source=null;}
  }
  if(source==null){
   var cue=CueFor(selected);
   var initial=previewPoster;
   if(initial==null||initial.Length!=outW*outH*4)initial=Renderer.RenderImage(selectedSource,outW,outH,PlacementNow());
   source=new VideoSession(SourcePath(selected),outW,outH,activeProgramFps,PlacementNow(),videoLoop.Checked,
    initial,ProgramAudio,GainFor(selected),SpeedFor(selected),!cue.AutoStart,cue.InSeconds,cue.OutSeconds,selected,true);
  }
  source.SetAudioGain(GainFor(selected));
  return source;
 }
 readonly NumericUpDown videoSpeed=new NumericUpDown{Name="VideoSpeed",Minimum=.5m,Maximum=5m,Increment=.1m,DecimalPlaces=1,Value=1,Width=72,Enabled=false,AccessibleName="Velocità video"};bool loadingSpeed;
 sealed class VideoCueField : NumericUpDown {
  public void Commit() { ValidateEditText(); }
 }
 readonly VideoCueField videoIn=new VideoCueField{Name="VideoInSeconds",Minimum=0,Maximum=86400,DecimalPlaces=2,Increment=.1m,Width=78};
 readonly VideoCueField videoOut=new VideoCueField{Name="VideoOutSeconds",Minimum=0,Maximum=86400,DecimalPlaces=2,Increment=.1m,Width=78};
 bool CommitVideoCueOnEnter(Keys key,Control focused) {
  if(key!=Keys.Enter||focused==null)return false;
  var field=(focused as VideoCueField)??(focused.Parent as VideoCueField);
  if(field==null)return false;
  field.Commit();
  return true;
 }
 VideoTimeline previewTimeline;
 readonly VideoTimeline programTimeline=new VideoTimeline("ProgramTimeline");
 bool previewPaused=true;
 double? previewResumePosition;
 readonly CheckBox videoAutoStart=new CheckBox{Name="VideoAutoStart",Text="Autostart",Checked=true,AutoSize=true};bool loadingVideoCue;readonly FlowLayoutPanel videoCueControls=new FlowLayoutPanel{Name="VideoCueControls",Dock=DockStyle.Fill,WrapContents=false};
 VideoCue CueFor(string path){VideoCue value;return path!=null&&settings.VideoCues.TryGetValue(path,out value)?value:new VideoCue();}
 void LoadPreviewDuration(){
  preview.HeadingDetail="";previewMetadata=null;
  string path=SourcePath(selected);
  if(String.IsNullOrEmpty(path)||selectedSource==null){preview.Footer="";preview.Invalidate();return;}
  string name=System.IO.Path.GetFileName(path);
  if(!VideoTools.IsVideo(path)){preview.Footer=name+" - "+selectedSource.Width+" x "+selectedSource.Height;preview.Invalidate();return;}
  preview.Footer=name+" - lettura metadati...";preview.Invalidate();
  previewMetadata=Task.Run(()=>{
   Size size=Size.Empty;double seconds=0;
   try{size=VideoMetadata.Dimensions(path);}catch{}
   try{seconds=VideoMetadata.Duration(path);}catch{}
   string resolution=size.IsEmpty?"risoluzione non disponibile":size.Width+" x "+size.Height;
   string duration="durata non disponibile";
   if(seconds>0){var time=TimeSpan.FromSeconds(seconds);duration=String.Format("durata {0:00}:{1:00}:{2:00}",(int)time.TotalHours,time.Minutes,time.Seconds);}
   return name+" - "+resolution+" - "+duration;
  });
 }
 void UpdatePreviewDuration(){var task=previewMetadata;if(task==null||!task.IsCompleted)return;previewMetadata=null;preview.Footer=task.Status==TaskStatus.RanToCompletion?task.Result:"Metadati non disponibili";preview.Invalidate();}
 void LoadVideoCue(){loadingVideoCue=true;try{bool enabled=VideoTools.IsVideo(SourcePath(selected));var cue=CueFor(selected);videoIn.Enabled=videoOut.Enabled=videoAutoStart.Enabled=enabled;videoIn.Value=(decimal)Math.Min(86400,cue.InSeconds);videoOut.Value=(decimal)Math.Min(86400,cue.OutSeconds);videoAutoStart.Checked=cue.AutoStart;}finally{loadingVideoCue=false;}}
 readonly Button markEntry=new Button{Text="Punta Entrata",AutoSize=true};
 readonly Button markExit=new Button{Text="Punta Uscita",AutoSize=true};
 readonly Button resetInterval=new Button{Text="Reset intervallo",AutoSize=true};
 byte[] previewTransformFrame;
 Size previewTransformSize;
 Placement previewTransformPlacement;
 DateTime nextScrub;
 double? lastScrub;
 bool seekFallbackAttempted;

 void SaveVideoCue(){
  if(loadingVideoCue||!VideoTools.IsVideo(SourcePath(selected)))return;
  StoreVideoCue(new VideoCue{InSeconds=(double)videoIn.Value,OutSeconds=(double)videoOut.Value,AutoStart=videoAutoStart.Checked});
 }
 void StoreVideoCue(VideoCue cue){
  try{
   cue.Validate();
   double duration=VideoMetadata.Duration(SourcePath(selected));
   if(duration>0&&(cue.InSeconds>=duration||cue.OutSeconds>duration+.01))
    throw new ArgumentException("Entrata e uscita devono rientrare nella durata del video.");
   double position=PreviewPosition();
   settings.VideoCues[selected]=cue;
   LoadVideoCue();PrepareProgramVideo();Save();UpdateIntervalButtons();
   if(selectionVideo!=null)SeekPreview(position);
   else previewResumePosition=null;
  }catch(Exception e){status.Text=e.Message;LoadVideoCue();}
 }
 double PreviewPosition(){
  if(selectionVideo==null)return previewResumePosition??CueFor(selected).InSeconds;
  VideoPlaybackStatus playback;selectionVideo.ReadPlaybackFrame(out playback);
  return playback.MediaPosition;
 }
 void MarkVideoPoint(bool entry){
  if(selectionVideo==null)return;
  double position=Math.Min(86400,Math.Max(0,Math.Round(PreviewPosition(),2)));
  var current=CueFor(selected);
  var cue=new VideoCue{InSeconds=current.InSeconds,OutSeconds=current.OutSeconds,AutoStart=current.AutoStart};
  if(entry){
   cue.InSeconds=position;
   if(cue.OutSeconds>0&&cue.OutSeconds<=position)cue.OutSeconds=0;
  }else{
   cue.OutSeconds=position;
   if(position>0&&cue.InSeconds>=position)cue.InSeconds=0;
  }
  StoreVideoCue(cue);
 }
 static bool OutsideVideoCue(double position,VideoCue cue){
  return position<cue.InSeconds||cue.OutSeconds>0&&position>=cue.OutSeconds;
 }
 void UpdateIntervalButtons(){
  var cue=CueFor(selected);
  double position=previewTimeline.ScrubPosition??PreviewPosition();
  // Compare the same precision used by the cue fields and the mark buttons.
  bool movedFromEntry=(previewTimeline.ScrubPosition.HasValue||selectionVideo!=null)&&Math.Round(position,2)!=Math.Round(cue.InSeconds,2);
  markEntry.Enabled=markExit.Enabled=selectionVideo!=null;
  resetInterval.Enabled=cue.InSeconds>0||cue.OutSeconds>0;
  Color normal=darkMode!=null&&darkMode.Checked?Color.FromArgb(38,40,44):SystemColors.Control;
  markEntry.BackColor=markExit.BackColor=movedFromEntry?Color.PaleGreen:normal;
  resetInterval.BackColor=resetInterval.Enabled?Color.PaleGreen:normal;
  Color text=darkMode!=null&&darkMode.Checked?Color.Gainsboro:SystemColors.ControlText;
  markEntry.ForeColor=markExit.ForeColor=movedFromEntry?Color.Black:text;
  resetInterval.ForeColor=resetInterval.Enabled?Color.Black:text;
 }
 void CommitPreviewScrub(double seconds){
  bool alreadyRequested=lastScrub==seconds;
  lastScrub=null;
  if(!alreadyRequested)SeekPreview(seconds);
 }
 void UpdatePreviewScrub(){
  double? target=previewTimeline.ScrubPosition;
  if(!target.HasValue||target==lastScrub||DateTime.UtcNow<nextScrub||selectionVideo==null)return;
  if(selectionVideo.DecodedFrames==0&&!selectionVideo.Ended)return;
  nextScrub=DateTime.UtcNow.AddMilliseconds(200);
  lastScrub=target;
  SeekPreview(target.Value);
 }
 void SeekPreview(double seconds){
  seekFallbackAttempted=false;
  ReplacePreviewVideo(seconds,false);
 }
 void ReplacePreviewVideo(double seconds,bool fallback){
  if(selectionVideo==null)return;
  var previous=selectionVideo;
  var cue=CueFor(selected);
  VideoPlaybackStatus clock;
  previous.ReadPlaybackFrame(out clock);
  seconds=ClampPreviewPosition(seconds,clock.MediaDuration);
  VideoSession replacement=null;
  try{
   replacement=CreatePreviewVideo(seconds,previous.Paused||previous.Ended||OutsideVideoCue(seconds,cue),previous.ReadFrame(),fallback);
   replacement.ActivateAudio(0);
   selectionVideo=replacement;
   replacement=null;
   previous.Dispose();
   selectionVideoSequence=0;
   PublishPreview();
   previewTransport.SetVideo(selectionVideo);
   UpdatePreviewTimeline();
  }catch(Exception e){
   if(replacement!=null)replacement.Dispose();
   status.Text="Seek video: "+e.Message;
  }
 }
 static double ClampPreviewPosition(double position,double duration){
  return Math.Max(0,duration>0?Math.Min(position,Math.Max(0,duration-.001)):position);
 }
 int PreviewVideoRate {get{return output!=null?activeProgramFps:previewOutput!=null?previewFps:(int)fps.Committed;}}
 VideoSession CreatePreviewVideo(double position,bool paused,byte[] initial,bool fallback=false){
  var cue=CueFor(selected);
  bool outside=OutsideVideoCue(position,cue);
  // Outside the cue, decode a still from the full file and keep the saved interval for Play and TAKE.
  return new VideoSession(SourcePath(selected),FrameWidth,FrameHeight,PreviewVideoRate,PlacementNow(),!outside&&videoLoop.Checked,
   initial,PreviewAudio,GainFor(selected),SpeedFor(selected),paused||outside,position,outside||fallback?0:cue.OutSeconds,selected,false,outside?position:cue.InSeconds);
 }
 void UpdatePreviewTimeline(){
  VideoPlaybackStatus clock=null;
  if(selectionVideo!=null){
   selectionVideo.ReadPlaybackFrame(out clock);
   var cue=CueFor(selected);clock.CueIn=cue.InSeconds;clock.CueOut=cue.OutSeconds;
  }
  else if(videoPending)return;
  previewTimeline.SetPlayback(clock);
 }

 double SpeedFor(string path){double value;return path!=null&&settings.VideoSpeeds.TryGetValue(path,out value)?value:1;}
 void LoadVideoSpeed(){LoadPreviewDuration();LoadVideoCue();loadingSpeed=true;try{videoSpeed.Enabled=VideoTools.IsVideo(SourcePath(selected));videoSpeed.Value=(decimal)Math.Max(.5,Math.Min(5,SpeedFor(selected)));}finally{loadingSpeed=false;}}
 void InitializeVideo(Control bar){previewTimeline=new VideoTimeline("PreviewTimeline",CommitPreviewScrub);previewTimeline.ScrubPositionChanged+=delegate{UpdateIntervalButtons();};preview.Parent.Controls.Add(previewTimeline);program.Parent.Controls.Add(programTimeline);program.Parent.Controls.SetChildIndex(programTimeline,1);bar.Height=100;var row=new FlowLayoutPanel{Name="VideoControls",Width=1000,Height=34,AutoScroll=true};bar.Controls.Add(row);row.Controls.Add(videoLoop);row.Controls.Add(videoStatus);var cueRow=videoCueControls;AddField(cueRow,"Entrata s",videoIn);cueRow.Controls.Add(markEntry);markEntry.Click+=delegate{MarkVideoPoint(true);};AddField(cueRow,"Uscita s (0 = fine)",videoOut);cueRow.Controls.Add(markExit);markExit.Click+=delegate{MarkVideoPoint(false);};cueRow.Controls.Add(resetInterval);resetInterval.Click+=delegate{StoreVideoCue(new VideoCue{AutoStart=CueFor(selected).AutoStart});};cueRow.Controls.Add(videoAutoStart);bar.Controls.Add(cueRow);videoIn.ValueChanged+=delegate{SaveVideoCue();};videoOut.ValueChanged+=delegate{SaveVideoCue();};videoAutoStart.CheckedChanged+=delegate{SaveVideoCue();};videoLoop.CheckedChanged+=delegate{if(!loading&&VideoTools.IsVideo(SourcePath(selected)))ApplyPlacement(PlacementNow(),true);};previewTransport.PlayPauseRequested+=delegate{ToggleVideo(false);};programTransport.PlayPauseRequested+=delegate{ToggleVideo(true);};previewTransport.RestartRequested+=delegate{RestartVideo(false,null);};programTransport.RestartRequested+=delegate{RestartVideo(true,null);};videoSpeed.ValueChanged+=delegate{if(loadingSpeed||selected==null||!VideoTools.IsVideo(SourcePath(selected)))return;double speed=(double)videoSpeed.Value;settings.VideoSpeeds[selected]=speed;PrepareProgramVideo();mutePreview.Checked=true;if(selectionVideo!=null)RestartVideo(false,speed);Save();};Disposed+=delegate{DiscardProgramPreroll();StopSelectionVideo();};}
 void PreservePreviewPlayback(){
  if(selectionVideo==null)return;
  VideoPlaybackStatus clock;selectionVideo.ReadPlaybackFrame(out clock);
  if(selectionVideo.DecodedFrames>0){
   previewTransformFrame=selectionVideo.ReadFrame();
   previewTransformSize=selectionVideo.FrameSize;
   previewTransformPlacement=selectionVideo.FramePlacement;
  }
  previewPaused=selectionVideo.Paused||selectionVideo.Ended;
  previewResumePosition=ClampPreviewPosition(clock.MediaPosition,clock.MediaDuration);
 }
 void ResetPreviewPlayback(){previewPaused=true;previewResumePosition=null;previewTransformFrame=null;lastScrub=null;previewTimeline.SetPlayback(null);}
 void StopSelectionVideo(){videoPending=false;if(selectionVideo!=null){selectionVideo.Dispose();selectionVideo=null;}selectionVideoSequence=0;previewTransport.SetVideo(null);}
 void ScheduleSelectionVideo(){videoLoop.Enabled=VideoTools.IsVideo(SourcePath(selected));if(videoLoop.Enabled&&pending!=null){videoPending=true;videoDue=DateTime.UtcNow.AddMilliseconds(150);}}
 void StartSelectionVideo(){seekFallbackAttempted=false;StopSelectionVideo();videoLoop.Enabled=VideoTools.IsVideo(SourcePath(selected));if(!videoLoop.Enabled||pending==null)return;var cue=CueFor(selected);selectionVideo=CreatePreviewVideo(previewResumePosition??cue.InSeconds,previewPaused,pending);selectionVideo.ActivateAudio(0);PublishPreview();previewTransport.SetVideo(selectionVideo);}
 void ToggleVideo(bool onProgram){var video=onProgram?(output==null?null:output.CurrentVideo):selectionVideo;if(video==null)return;if(!onProgram&&(OutsideVideoCue(PreviewPosition(),CueFor(selected))||seekFallbackAttempted)){SeekPreview(CueFor(selected).InSeconds);if(selectionVideo!=video)selectionVideo.SetPaused(false);return;}if(video.Ended&&!video.Paused){RestartVideo(onProgram,null);return;}video.SetPaused(!video.Paused);(onProgram?programTransport:previewTransport).SetVideo(video);}
 void RestartVideo(bool onProgram,double? newSpeed){RestartVideoCore(onProgram,newSpeed,true);}
 bool RestartVideoCore(bool onProgram,double? newSpeed,bool showError){var video=onProgram?(output==null?null:output.CurrentVideo):selectionVideo;if(video==null)return false;VideoSession replacement=null;bool adopted=false;try{double speed=newSpeed??video.Speed;replacement=onProgram?video.Restart(speed,video.Paused,GainFor(video.AssetKey)):CreatePreviewVideo(CueFor(video.AssetKey).InSeconds,video.Paused,video.ReadFrame());if(onProgram){System.Threading.SpinWait.SpinUntil(()=>replacement.DecodedFrames>0||replacement.Error!=null,1500);output.CueSource(replacement,replacement.ReadFrame(),0,video.AssetKey);adopted=true;}else{replacement.ActivateAudio(0);selectionVideo=replacement;adopted=true;selectionVideoSequence=0;video.Dispose();pending=replacement.ReadFrame();preview.SetFrame(Renderer.ToBitmap(pending,FrameWidth,FrameHeight),FrameWidth,FrameHeight);PublishPreview();}(onProgram?programTransport:previewTransport).SetVideo(replacement);return true;}catch(Exception e){status.Text="Controllo video: "+e.Message;if(showError)MessageBox.Show(e.Message,"Controllo video");(onProgram?programTransport:previewTransport).SetVideo(onProgram?(output==null?null:output.CurrentVideo):selectionVideo);return false;}finally{if(!adopted&&replacement!=null)replacement.Dispose();}}
 void UpdateSelectionVideo(){UpdatePreviewDuration();programTransport.SetVideo(output==null?null:output.CurrentVideo);if(videoPending&&DateTime.UtcNow>=videoDue){try{StartSelectionVideo();}catch(Exception e){videoStatus.Text=e.Message;return;}}UpdatePreviewScrub();UpdatePreviewTimeline();UpdateIntervalButtons();if(selectionVideo==null){videoStatus.Text="";return;}if(selectionVideo.Ended&&selectionVideo.DecodedFrames==0&&!seekFallbackAttempted&&selectionVideo.StartSeconds>0){
   seekFallbackAttempted=true;
   ReplacePreviewVideo(Math.Max(0,selectionVideo.StartSeconds-Math.Max(.05,2.0/PreviewVideoRate)),true);
  }
  previewTransport.SetVideo(selectionVideo);videoStatus.Text=selectionVideo.Error??(selectionVideo.Ended?"Video terminato · ultimo fotogramma":selectionVideo.Paused?"Video in pausa":videoLoop.Checked?"Video in loop · "+(PreviewAudio==null?"audio Preview spento":"audio Preview abilitato"):"Video in riproduzione · "+(PreviewAudio==null?"audio Preview spento":"audio Preview abilitato"));long sequence=System.Threading.Interlocked.Read(ref selectionVideo.DecodedFrames);if(sequence==selectionVideoSequence)return;selectionVideoSequence=sequence;pending=selectionVideo.ReadFrame();preview.SetFrame(Renderer.ToBitmap(pending,FrameWidth,FrameHeight),FrameWidth,FrameHeight);}
}
}
