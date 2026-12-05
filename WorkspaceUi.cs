using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace Lumen {
 internal static class WorkspaceUi {
  internal static readonly Color CardColor=Color.FromArgb(22,30,41),Border=Color.FromArgb(46,61,77);
  internal static bool IsHeading(Control c){var l=c as Label;return l!=null&&l.Font.Bold&&l.Font.Size>=11;}
  internal static Button Button(string text,int width,EventHandler click){var b=new RoundedButton{Text=text,Width=width,Height=38,BackColor=Studio.Surface,ForeColor=Studio.Ink,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};b.FlatAppearance.BorderSize=0;b.Click+=click;return b;}
  internal static CardGrid Cardify(FlowLayoutPanel old,Func<Control,bool> isHeading){var parent=old.Parent;var children=old.Controls.Cast<Control>().ToArray();old.SuspendLayout();var groups=new List<List<Control>>();List<Control> current=null;foreach(var c in children){if(current==null||(isHeading(c)&&current.Count>0)){current=new List<Control>();groups.Add(current);}old.Controls.Remove(c);current.Add(c);}parent.Controls.Remove(old);old.Dispose();var grid=new CardGrid(groups);parent.Controls.Add(grid);grid.BringToFront();return grid;}
  static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<=0){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  sealed class RoundedButton:Button {
   bool hover,down;
   public RoundedButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
   protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=false;down=false;Invalidate();base.OnMouseLeave(e);}
   protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
   protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
   protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Studio.Bg:Parent.BackColor);Color bg=BackColor;if(!Enabled)bg=Color.FromArgb(34,41,50);else if(down)bg=ControlPaint.Dark(bg,.12f);else if(hover)bg=ControlPaint.Light(bg,.15f);using(var p=Round(new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),8))using(var b=new SolidBrush(bg))using(var pen=new Pen(Focused?Studio.Accent:Border)){g.FillPath(b,p);g.DrawPath(pen,p);}var r=new Rectangle(Padding.Left+7,2,Math.Max(1,Width-Padding.Horizontal-14),Math.Max(1,Height-4));var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|(TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter);TextRenderer.DrawText(g,Text,Font,r,Enabled?ForeColor:Studio.Muted,flags);}
  }
  internal sealed class CardGrid:Panel {
   readonly Panel canvas=new Panel();readonly List<FlowLayoutPanel> cards=new List<FlowLayoutPanel>();readonly List<bool> included=new List<bool>();bool arranging;
   internal CardGrid(List<List<Control>> groups){Dock=DockStyle.Fill;AutoScroll=true;BackColor=Studio.Bg;canvas.Dock=DockStyle.Top;canvas.BackColor=Studio.Bg;Controls.Add(canvas);foreach(var group in groups){var f=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=CardColor,Padding=new Padding(12),Margin=new Padding(0),AutoScroll=false};foreach(var c in group){c.Margin=new Padding(0,2,0,5);if(c is Label){var l=(Label)c;if(IsHeading(l))l.ForeColor=Studio.Ink;else if(l.ForeColor==Studio.Muted)l.ForeColor=Studio.Muted;}if(c is Button){c.Height=Math.Max(38,c.Height);}var nested=c as FlowLayoutPanel;if(nested!=null){nested.Height=Math.Max(46,nested.Height);nested.BackColor=CardColor;foreach(Control inner in nested.Controls)if(inner is Button)inner.Height=36;}f.Controls.Add(c);}cards.Add(f);included.Add(true);canvas.Controls.Add(f);}Resize+=delegate{Arrange();};VisibleChanged+=delegate{Arrange();};Arrange();}
   internal int GroupCount{get{return cards.Count;}}
   public void SelectGroups(Func<int,bool> predicate){for(int i=0;i<cards.Count;i++){included[i]=predicate(i);cards[i].Visible=included[i];}AutoScrollPosition=Point.Empty;Arrange();}
   void Arrange(){if(arranging||ClientSize.Width<50)return;arranging=true;try{canvas.SuspendLayout();int usable=Math.Max(400,ClientSize.Width-22),gap=12;int cols=usable>=840?2:1;int width=(usable-(cols-1)*gap)/cols;int[] y=new int[cols];for(int i=0;i<cards.Count;i++){var card=cards[i];if(!included[i])continue;int col=0;for(int k=1;k<cols;k++)if(y[k]<y[col])col=k;int content=width-24;card.SuspendLayout();int h=24;foreach(Control c in card.Controls){c.Width=content;var flow=c as FlowLayoutPanel;if(flow!=null&&flow.Controls.Count>0){int total=0;foreach(Control child in flow.Controls)total+=child.Width+child.Margin.Horizontal;if(total>content&&flow.Controls.Cast<Control>().All(x=>x is Button)){int w=Math.Max(60,(content-6*flow.Controls.Count)/flow.Controls.Count);foreach(Control child in flow.Controls)child.Width=w;}}h+=c.Height+c.Margin.Vertical;}card.Bounds=new Rectangle(col*(width+gap),y[col],width,h);card.ResumeLayout(true);y[col]+=h+gap;}canvas.Height=Math.Max(1,y.Max());AutoScrollMinSize=new Size(usable,canvas.Height);canvas.ResumeLayout(true);}finally{arranging=false;}}
  }
 }
}
