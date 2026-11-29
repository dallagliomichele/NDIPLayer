using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ImageNdi {
// This control owns its display bitmap. Guides are painted here, never into a video frame.
public class PreviewCanvas:Control {
 Bitmap image;
 int frameWidth=1920,frameHeight=1080;
 public string Heading="SELEZIONE";
 public string Footer="Scacchiera = trasparenza · Premi TAKE per andare in onda";
 public Color BorderColor=Color.FromArgb(55,205,245);
 public string HeadingDetail="";
 public bool InteractionEnabled;public bool ShowFooter=true;public bool ShowHeadingTitle=true;public bool ShowResolutionText=true;
 public event EventHandler DragStarted;
 public event EventHandler<PreviewDragEventArgs> DragMoved;
 public event EventHandler DragCompleted;
 public event EventHandler<PreviewZoomEventArgs> ZoomRequested;
 public event EventHandler ImageDoubleClicked;
 bool dragging;Point dragOrigin;Rectangle dragFrame;
 public PreviewCanvas(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(30,32,36);SetStyle(ControlStyles.Selectable|ControlStyles.StandardClick|ControlStyles.StandardDoubleClick,true);TabStop=true;}
 protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);if(!InteractionEnabled||image==null||e.Button!=MouseButtons.Left||!FrameBounds(ClientSize,frameWidth,frameHeight,ShowFooter,ShowResolutionText).Contains(e.Location))return;CancelInteraction();if(ImageDoubleClicked!=null)ImageDoubleClicked(this,EventArgs.Empty);}
 public void CancelInteraction(){if(!dragging)return;dragging=false;Capture=false;Cursor=Cursors.Default;if(DragCompleted!=null)DragCompleted(this,EventArgs.Empty);}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);var frame=FrameBounds(ClientSize,frameWidth,frameHeight,ShowFooter,ShowResolutionText);if(!InteractionEnabled||image==null||e.Button!=MouseButtons.Left||!frame.Contains(e.Location))return;Focus();dragOrigin=e.Location;dragFrame=frame;dragging=true;Capture=true;Cursor=Cursors.SizeAll;if(DragStarted!=null)DragStarted(this,EventArgs.Empty);}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!dragging)return;if(!InteractionEnabled||image==null){CancelInteraction();return;}var delta=PlacementCoordinates.DragDelta(dragOrigin,e.Location,dragFrame,frameWidth,frameHeight);if(DragMoved!=null)DragMoved(this,new PreviewDragEventArgs(delta));}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left)CancelInteraction();}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)CancelInteraction();}
 protected override void OnResize(EventArgs e){CancelInteraction();base.OnResize(e);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);if(InteractionEnabled&&image!=null)Focus();}
 protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);var frame=FrameBounds(ClientSize,frameWidth,frameHeight,ShowFooter,ShowResolutionText);if(!InteractionEnabled||image==null||dragging||!frame.Contains(e.Location))return;if(ZoomRequested!=null)ZoomRequested(this,new PreviewZoomEventArgs(e.Delta,(ModifierKeys&Keys.Shift)!=0,new PointF((e.X-frame.Left)*(float)frameWidth/frame.Width,(e.Y-frame.Top)*(float)frameHeight/frame.Height)));}
 public static Rectangle FrameBounds(Size viewport,int width,int height){return FrameBounds(viewport,width,height,true);}
 public static Rectangle FrameBounds(Size viewport,int width,int height,bool showFooter){return FrameBounds(viewport,width,height,showFooter,true);}
 public static Rectangle FrameBounds(Size viewport,int width,int height,bool showFooter,bool showHeading){
  int top=showHeading?36:6, bottom=showFooter?(showHeading?36:24):12;
  int availableWidth=Math.Max(0,viewport.Width-40), availableHeight=Math.Max(0,viewport.Height-top-bottom);
  if(availableWidth==0||availableHeight==0||width<=0||height<=0)return Rectangle.Empty;
  double factor=Math.Min((double)availableWidth/width,(double)availableHeight/height);
  int w=Math.Max(1,(int)Math.Floor(width*factor)),h=Math.Max(1,(int)Math.Floor(height*factor));
  return new Rectangle((viewport.Width-w)/2,top+(availableHeight-h)/2,w,h);
 }
 public void SetFrame(Bitmap next,int width,int height){if(next==null||width!=frameWidth||height!=frameHeight)CancelInteraction();var old=image;image=next;frameWidth=width;frameHeight=height;if(old!=null)old.Dispose();Invalidate();}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);DrawPreview(e.Graphics,ClientSize);}
 public void DrawPreview(Graphics graphics,Size viewport){
  graphics.Clear(BackColor);
  var frame=FrameBounds(viewport,frameWidth,frameHeight,ShowFooter,ShowResolutionText);
  if(frame.IsEmpty)return;
  if(ShowResolutionText)TextRenderer.DrawText(graphics,(ShowHeadingTitle?Heading+" · ":"")+frameWidth+" × "+frameHeight+HeadingDetail,Font,new Rectangle(12,8,Math.Max(1,viewport.Width-24),22),Color.Gainsboro,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
  var saved=graphics.Save();
  try {
   graphics.SetClip(frame);
   using(var light=new SolidBrush(Color.FromArgb(120,120,120)))using(var dark=new SolidBrush(Color.FromArgb(88,88,88))){
    graphics.FillRectangle(dark,frame);
    for(int y=frame.Top;y<frame.Bottom;y+=12)for(int x=frame.Left;x<frame.Right;x+=12)
     if(((x-frame.Left)/12+(y-frame.Top)/12)%2==0)graphics.FillRectangle(light,x,y,12,12);
   }
   if(image!=null){graphics.CompositingMode=CompositingMode.SourceOver;graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;graphics.DrawImage(image,frame);}
  } finally {graphics.Restore(saved);}
  if(BorderColor.A!=0)using(var border=new Pen(BorderColor,2)) graphics.DrawRectangle(border,frame.Left-1,frame.Top-1,frame.Width+1,frame.Height+1);
  if(ShowFooter)TextRenderer.DrawText(graphics,Footer,Font,new Rectangle(12,viewport.Height-24,Math.Max(1,viewport.Width-24),22),Color.Gainsboro,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
 }
 protected override void Dispose(bool disposing){if(disposing&&image!=null){image.Dispose();image=null;}base.Dispose(disposing);}
}
// Icons are drawn as shapes: font glyphs for play/pause/restart are missing or tiny on many Windows setups.
sealed class TransportButton:Control {
 readonly bool restart;bool showPlay,hot;
 public bool ShowPlay {get{return showPlay;}set{if(showPlay==value)return;showPlay=value;Invalidate();}}
 public TransportButton(bool restartIcon){restart=restartIcon;showPlay=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.StandardClick,true);Cursor=Cursors.Hand;TabStop=false;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(!Enabled?Color.FromArgb(45,46,49):hot?Color.FromArgb(95,95,95):Color.FromArgb(70,70,70));float cx=Width/2f,cy=Height/2f,s=Math.Min(Width,Height)*.28f;
  using(var icon=new SolidBrush(Enabled?Color.White:Color.FromArgb(105,105,105))){
   if(restart){g.FillRectangle(icon,cx-s-1,cy-s,3,s*2);g.FillPolygon(icon,new[]{new PointF(cx+s,cy-s),new PointF(cx+s,cy+s),new PointF(cx-s+4,cy)});}
   else if(showPlay)g.FillPolygon(icon,new[]{new PointF(cx-s*.7f,cy-s),new PointF(cx-s*.7f,cy+s),new PointF(cx+s,cy)});
   else{g.FillRectangle(icon,cx-s*.8f,cy-s,s*.6f,s*2);g.FillRectangle(icon,cx+s*.2f,cy-s,s*.6f,s*2);}
  }
  using(var pen=new Pen(Color.FromArgb(120,120,120)))g.DrawRectangle(pen,0,0,Width-1,Height-1);}
}
// Video controls live in the lower left corner of the monitor.
public sealed class VideoTransportBar:Panel {
 public event EventHandler PlayPauseRequested,RestartRequested;
 readonly TransportButton play=new TransportButton(false){Name="VideoPlayPause",AccessibleName="Riproduci o metti in pausa",Bounds=new Rectangle(8,3,38,34)};
 readonly TransportButton restart=new TransportButton(true){Name="VideoRestart",AccessibleName="Riavvia video",Bounds=new Rectangle(50,3,38,34)};
 public VideoTransportBar(){Size=new Size(100,40);BackColor=Color.FromArgb(30,32,35);Enabled=false;Visible=false;Controls.Add(play);Controls.Add(restart);play.Click+=delegate{if(PlayPauseRequested!=null)PlayPauseRequested(this,EventArgs.Empty);};restart.Click+=delegate{if(RestartRequested!=null)RestartRequested(this,EventArgs.Empty);};}
 public void SetVideo(VideoSession video){Visible=video!=null;Enabled=video!=null;play.ShowPlay=video==null||video.Paused||video.Ended;}
}
// Times are absolute within the original file. Preview commits one seek per drag.
sealed class VideoTimeline : Control {
 readonly Action<double> seek;
 public event Action<double?> ScrubPositionChanged;
 public double? ScrubPosition {get{return dragging?(double?)dragPosition:null;}}
 bool hasVideo, dragging;
 double duration, position, entry, exit, dragPosition;

 public VideoTimeline(string name, Action<double> seek = null) {
  Name = name;
  this.seek = seek;
  AccessibleName = seek == null ? "Avanzamento Program" : "Posizione video Preview";
  Dock = DockStyle.Bottom;
  Height = 20;
  DoubleBuffered = true;
  ResizeRedraw = true;
  Visible = false;
  TabStop = false;
 }

 public void SetPlayback(VideoPlaybackStatus playback) {
  bool present = playback != null;
  double total = present ? playback.MediaDuration : 0;
  double current = present ? playback.MediaPosition : 0;
  double start = present ? playback.CueIn : 0;
  double end = present && playback.CueOut > 0 ? Math.Min(total, playback.CueOut) : total;
  if (hasVideo == present && duration == total && position == current && entry == start && exit == end) return;
  if (dragging && (!present || duration != total || entry != start || exit != end)) Capture = false;
  hasVideo = present;
  duration = total;
  position = current;
  entry = start;
  exit = end;
  Visible = present;
  Cursor = seek != null && duration > 0 ? Cursors.Hand : Cursors.Default;
  Invalidate();
 }

 Rectangle Track { get { return new Rectangle(8, 1, Math.Max(1, Width - 16), Math.Max(1, Height - 2)); } }
 int XAt(Rectangle track, double seconds) {
  return track.Left + (int)Math.Round((track.Width - 1) * Math.Max(0, Math.Min(1, seconds / duration)));
 }

 protected override void OnPaint(PaintEventArgs e) {
  e.Graphics.Clear(Parent == null ? Color.Black : Parent.BackColor);
  var track = Track;
  e.Graphics.FillRectangle(Brushes.Gray, track);
  double shown = dragging ? dragPosition : position;
  if (duration > 0 && exit > entry) {
   int first = XAt(track, entry), last = XAt(track, exit);
   int head = XAt(track, shown);
   e.Graphics.FillRectangle(Brushes.Honeydew, first, track.Top, last - first + 1, track.Height);
   if(head>=first)e.Graphics.FillRectangle(Brushes.LightGreen, first, track.Top, Math.Min(last,head) - first + 1, track.Height);
   using (var pen = new Pen(shown<entry||shown>exit?Color.White:Color.DarkGreen, 2))
    e.Graphics.DrawLine(pen, head, track.Top, head, track.Bottom - 1);
  }
  track.Inflate(-4, 0);
  var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
  TextRenderer.DrawText(e.Graphics, FormatTime(shown), Font, track, Color.Black, flags);
  if (track.Width >= 135)
   TextRenderer.DrawText(e.Graphics, duration > 0 ? FormatTime(duration) : "--:--", Font, track, Color.Black, flags | TextFormatFlags.Right);
 }

 static string FormatTime(double seconds) {
  var time = TimeSpan.FromSeconds(seconds);
  return String.Format("{0:00}:{1:00}:{2:00}.{3}", (int)time.TotalHours, time.Minutes, time.Seconds, time.Milliseconds / 100);
 }

 void MoveHead(int x) {
  var track = Track;
  double fraction = Math.Max(0, Math.Min(1, (x - track.Left) / (double)Math.Max(1, track.Width - 1)));
  dragPosition = fraction * duration;
  if(ScrubPositionChanged!=null)ScrubPositionChanged(dragPosition);
  Invalidate();
 }

 protected override void OnMouseDown(MouseEventArgs e) {
  base.OnMouseDown(e);
  if (seek == null || e.Button != MouseButtons.Left || duration <= 0 || !Track.Contains(e.Location)) return;
  dragging = true;
  Capture = true;
  MoveHead(e.X);
 }

 protected override void OnMouseMove(MouseEventArgs e) {
  base.OnMouseMove(e);
  if (dragging) MoveHead(e.X);
 }

 protected override void OnMouseUp(MouseEventArgs e) {
  base.OnMouseUp(e);
  if (!dragging || e.Button != MouseButtons.Left) return;
  MoveHead(e.X);
  double target = dragPosition;
  Capture = false;
  seek(target);
 }

 protected override void OnMouseCaptureChanged(EventArgs e) {
  base.OnMouseCaptureChanged(e);
  if (Capture || !dragging) return;
  dragging = false;
  if(ScrubPositionChanged!=null)ScrubPositionChanged(null);
  Invalidate();
 }
}
public sealed class PreviewDragEventArgs:EventArgs {public readonly PointF Delta;public PreviewDragEventArgs(PointF delta){Delta=delta;}}
public sealed class PreviewZoomEventArgs:EventArgs {public readonly int Delta;public readonly bool Fine;public readonly PointF Anchor;public PreviewZoomEventArgs(int delta,bool fine,PointF anchor){Delta=delta;Fine=fine;Anchor=anchor;}}
}
