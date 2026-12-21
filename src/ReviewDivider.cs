using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Cdz {
  sealed partial class ReviewDivider : Control {
    internal const int DefaultWidthRequest=Int32.MinValue;
    internal Action<int> MoveTo;
    internal Action Commit;
    internal double ScaleFactor {get{return Math.Max(1,DeviceDpi/96.0);}}
    bool hover,dragging;
    int offset,start;

    internal ReviewDivider(){
      DoubleBuffered=true;
      SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardDoubleClick,true);
      Cursor=Cursors.VSplit;
      AccessibleRole=AccessibleRole.Separator;
      AccessibleName="Ширина панели разбора";
      AccessibleDescription="Перетащите границу или используйте стрелки. Двойной щелчок или Home вернёт исходную ширину.";
      TabStop=true;
    }
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);
      var g=e.Graphics;
      bool active=hover||dragging||Focused;
      if(active)using(var tint=new SolidBrush(Color.FromArgb(32,ForeColor)))g.FillRectangle(tint,ClientRectangle);
      g.SmoothingMode=SmoothingMode.AntiAlias;
      float mid=(Width-1)*.5f,y=Height*.5f,span=(float)(18*ScaleFactor);
      using(var pen=new Pen(ForeColor,(float)((active?4:3)*ScaleFactor))){
        pen.StartCap=pen.EndCap=LineCap.Round;
        g.DrawLine(pen,mid,y-span,mid,y+span);
      }
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){
      base.OnMouseDown(e);
      if(e.Button!=MouseButtons.Left)return;
      Focus();
      if(e.Clicks==2){MoveTo(DefaultWidthRequest);Commit();return;}
      start=Left;offset=e.X;dragging=true;Capture=true;Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
      base.OnMouseMove(e);
      if(dragging&&Capture&&e.X!=offset)MoveTo(Left+e.X-offset);
    }
    void Finish(){
      if(!dragging)return;
      dragging=false;Capture=false;Invalidate();
      if(Left!=start)Commit();
    }
    protected override void OnMouseUp(MouseEventArgs e){
      if(e.Button==MouseButtons.Left)Finish();
      base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
      base.OnMouseCaptureChanged(e);
      if(!Capture)Finish();
    }
    protected override bool IsInputKey(Keys key){
      return key==Keys.Left||key==Keys.Right||key==Keys.Home||base.IsInputKey(key);
    }
    protected override void OnKeyDown(KeyEventArgs e){
      base.OnKeyDown(e);
      if(dragging||e.Modifiers!=Keys.None)return;
      int step=(int)Math.Round(16*ScaleFactor);
      if(e.KeyCode==Keys.Home)MoveTo(DefaultWidthRequest);
      else if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)MoveTo(Left+(e.KeyCode==Keys.Left?-step:step));
      else return;
      e.Handled=true;Commit();
    }
  }
}
