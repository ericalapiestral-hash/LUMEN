using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace Lumen {
 internal static class WorkspaceUi {
  internal static readonly Color CardColor=Color.FromArgb(22,28,39),Border=Color.FromArgb(43,55,71),Track=Color.FromArgb(54,68,86),Quiet=Color.FromArgb(16,22,32),Blue=Color.FromArgb(133,165,255);
  static readonly ToolTip Hints=new ToolTip{AutoPopDelay=6500,InitialDelay=550,ReshowDelay=100};
  internal static bool IsHeading(Control c){var l=c as Label;return l!=null&&l.Font.Bold&&l.Font.Size>=11;}
  internal static Button Button(string text,int width,EventHandler click){var b=new RoundedButton{Text=text,Width=width,Height=42,BackColor=Studio.Surface,ForeColor=Studio.Ink,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};b.FlatAppearance.BorderSize=0;b.Click+=click;Hints.SetToolTip(b,text);return b;}
  internal static CardGrid Cardify(FlowLayoutPanel old,Func<Control,bool> isHeading,int wideGroups=0){var parent=old.Parent;var children=old.Controls.Cast<Control>().ToArray();old.SuspendLayout();var groups=new List<List<Control>>();List<Control> current=null;foreach(var c in children){if(current==null||(isHeading(c)&&current.Count>0)){current=new List<Control>();groups.Add(current);}old.Controls.Remove(c);current.Add(c);}parent.Controls.Remove(old);old.Dispose();var grid=new CardGrid(groups,wideGroups);parent.Controls.Add(grid);grid.BringToFront();return grid;}
  internal static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<=0){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  internal static void FillRound(Graphics g,RectangleF r,float radius,Color color){using(var p=Round(r,radius))using(var b=new SolidBrush(color))g.FillPath(b,p);}
  internal static void StrokeRound(Graphics g,RectangleF r,float radius,Color color){using(var p=Round(r,radius))using(var b=new Pen(color))g.DrawPath(b,p);}
  internal sealed class RoundedButton:Button {
   bool hover,down;
   public RoundedButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
   protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=false;down=false;Invalidate();base.OnMouseLeave(e);}
   protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
   protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
   protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Studio.Bg:Parent.BackColor);bool nav=Tag is string[];bool selected=nav&&BackColor==Studio.Accent;bool primary=!nav&&BackColor==Studio.Accent;Color bg=selected?Color.FromArgb(30,61,68):BackColor;if(!Enabled)bg=Color.FromArgb(31,37,48);else if(down)bg=ControlPaint.Dark(bg,.12f);else if(hover)bg=ControlPaint.Light(bg,.12f);
    if(!nav||hover||selected||Focused){var r=new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));if(primary&&Enabled){using(var path=Round(r,9))using(var brush=new LinearGradientBrush(r,bg,Color.FromArgb(86,190,236),0f))g.FillPath(brush,path);}else FillRound(g,r,9,bg);StrokeRound(g,r,9,Focused||selected?Studio.Accent:Border);}
    var fg=Enabled?(selected?Studio.Accent:ForeColor):Studio.Muted;var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
    if(nav){var data=(string[])Tag;bool compact=Text==data[1];if(selected)FillRound(g,new RectangleF(2,8,3,Math.Max(1,Height-16)),2,Studio.Accent);int ix=compact?(Width-22)/2:12;DrawIcon(g,data.Length>2?data[2]:"home",new Rectangle(ix,(Height-20)/2,20,20),fg);if(!compact)TextRenderer.DrawText(g,Text,Font,new Rectangle(43,0,Math.Max(1,Width-49),Height),fg,flags|TextFormatFlags.Left);}
    else TextRenderer.DrawText(g,Text,Font,new Rectangle(9,2,Math.Max(1,Width-18),Math.Max(1,Height-4)),fg,flags|TextFormatFlags.HorizontalCenter);
   }
  }
  internal static void DrawIcon(Graphics g,string name,Rectangle r,Color c){var saved=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/20f,r.Height/20f);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=new Pen(c,1.6f)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;switch(name){
    case "home":g.DrawLines(p,new[]{new Point(2,9),new Point(10,2),new Point(18,9)});g.DrawLines(p,new[]{new Point(4,8),new Point(4,17),new Point(8,17),new Point(8,12),new Point(12,12),new Point(12,17),new Point(16,17),new Point(16,8)});break;
    case "filter":for(int i=0;i<3;i++){int y=4+i*6,x=i==1?13:7;g.DrawLine(p,2,y,18,y);using(var b=new SolidBrush(CardColor))g.FillEllipse(b,x-2,y-2,4,4);g.DrawEllipse(p,x-2,y-2,4,4);}break;
    case "speed":g.DrawArc(p,2,3,16,16,180,180);g.DrawLine(p,10,11,15,6);g.DrawEllipse(p,9,10,2,2);g.DrawLine(p,3,15,17,15);break;
    case "wifi":g.DrawArc(p,1,3,18,18,220,100);g.DrawArc(p,4,7,12,12,220,100);g.DrawArc(p,7,11,6,6,220,100);g.DrawEllipse(p,9,16,2,2);break;
    case "gpu":g.DrawRectangle(p,4,4,12,12);g.DrawRectangle(p,7,7,6,6);for(int i=6;i<=14;i+=4){g.DrawLine(p,i,1,i,4);g.DrawLine(p,i,16,i,19);g.DrawLine(p,1,i,4,i);g.DrawLine(p,16,i,19,i);}break;
    case "monitor":g.DrawRectangle(p,2,3,16,12);g.DrawLine(p,10,15,10,18);g.DrawLine(p,6,18,14,18);g.DrawLines(p,new[]{new Point(4,10),new Point(7,10),new Point(9,6),new Point(12,12),new Point(15,8)});break;
    case "boost":g.DrawLines(p,new[]{new Point(11,1),new Point(3,11),new Point(9,11),new Point(8,19),new Point(17,8),new Point(11,8),new Point(11,1)});break;
    case "clean":g.DrawLine(p,3,5,17,5);g.DrawLine(p,7,2,13,2);g.DrawLines(p,new[]{new Point(5,5),new Point(6,17),new Point(14,17),new Point(15,5)});g.DrawLine(p,9,8,9,14);g.DrawLine(p,11,8,11,14);break;
    case "restore":g.DrawArc(p,3,3,14,14,220,305);g.DrawLines(p,new[]{new Point(2,2),new Point(2,8),new Point(8,8)});g.DrawLine(p,10,6,10,10);g.DrawLine(p,10,10,13,12);break;
    default:g.DrawEllipse(p,5,5,10,10);g.DrawEllipse(p,8,8,4,4);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,10+(float)Math.Cos(a)*5,10+(float)Math.Sin(a)*5,10+(float)Math.Cos(a)*9,10+(float)Math.Sin(a)*9);}break;
   }}g.Restore(saved);}
  internal sealed class Switch:CheckBox {
   public Switch(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;AutoSize=false;AccessibleRole=AccessibleRole.CheckButton;}
   protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
   protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?CardColor:Parent.BackColor);int w=42,h=23,x=Math.Max(0,Width-w-3),y=(Height-h)/2;Color active=Enabled?Studio.Accent:Track;FillRound(g,new RectangleF(x,y,w,h),12,Checked?active:Track);using(var b=new SolidBrush(Checked?Studio.Bg:Studio.Muted))g.FillEllipse(b,x+(Checked?w-h+3:3),y+3,h-6,h-6);if(Focused)StrokeRound(g,new RectangleF(x-2,y-2,w+4,h+4),13,Studio.Accent);TextRenderer.DrawText(g,Text,Font,new Rectangle(2,0,Math.Max(1,x-12),Height),Enabled?ForeColor:Studio.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);}
  }
  internal sealed class MetricTile:Panel {
   readonly Label title,value,detail;readonly string kind;
   public MetricTile(string label,string icon){kind=icon;BackColor=Quiet;title=new Label{Text=label,ForeColor=Studio.Muted,Font=new Font("Malgun Gothic",9,FontStyle.Bold),AutoEllipsis=true};value=new Label{Text="—",ForeColor=Studio.Ink,Font=new Font("Segoe UI",19,FontStyle.Bold),AutoEllipsis=true};detail=new Label{Text="측정 대기",ForeColor=Studio.Muted,Font=new Font("Malgun Gothic",8),AutoEllipsis=true};Controls.Add(title);Controls.Add(value);Controls.Add(detail);SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);Resize+=delegate{LayoutTile();};LayoutTile();}
   void LayoutTile(){title.Bounds=new Rectangle(13,9,Math.Max(1,Width-48),24);value.Bounds=new Rectangle(12,36,Math.Max(1,Width-24),40);detail.Bounds=new Rectangle(13,79,Math.Max(1,Width-26),25);FitValue();}
   void FitValue(){int size=19;using(var f=new Font("Segoe UI",19,FontStyle.Bold)){int width=TextRenderer.MeasureText(value.Text,f).Width;if(width>value.Width)size=Math.Max(10,Math.Min(19,(int)(19.0*value.Width/Math.Max(1,width))));}if(Math.Abs(value.Font.Size-size)>.1f){var old=value.Font;value.Font=new Font("Segoe UI",size,FontStyle.Bold);old.Dispose();}}
   public void Set(string v,string d){if(value.Text!=v){value.Text=v;FitValue();}if(detail.Text!=d)detail.Text=d;}
   protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;StrokeRound(e.Graphics,new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),10,Border);DrawIcon(e.Graphics,kind,new Rectangle(Width-32,12,18,18),Studio.Accent);}
  }
  internal sealed class MetricStrip:Panel {
   readonly MetricTile[] tiles;
   public MetricStrip(params MetricTile[] items){tiles=items;BackColor=CardColor;Width=382;Height=230;foreach(var t in items)Controls.Add(t);Resize+=delegate{ArrangeTiles();};}
   internal void ArrangeTiles(){int cols=Width>=700?4:2,gap=10,w=Math.Max(1,(Width-(cols-1)*gap)/cols);for(int i=0;i<tiles.Length;i++)tiles[i].Bounds=new Rectangle((i%cols)*(w+gap),(i/cols)*122,w,112);Height=((tiles.Length+cols-1)/cols)*122-10;}
  }
  internal sealed class Command {
   public readonly string Name,Description,Keywords;public readonly Action Open;
   public Command(string n,string d,string k,Action a){Name=n;Description=d;Keywords=k;Open=a;}
   public override string ToString(){return Name;}
  }
  internal static bool CommandMatches(Command c,string query){string text=c.Name+" "+c.Description+" "+c.Keywords;return (query??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).All(x=>text.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);}
  internal sealed class CommandPalette:Form {
   readonly Command[] commands;readonly TextBox search;readonly ListBox results;readonly Label info;
   public Command SelectedCommand{get;private set;}
   public CommandPalette(Command[] items){commands=items;Text="LUMEN · 빠른 찾기";FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MinimizeBox=false;MaximizeBox=false;BackColor=Studio.Bg;ForeColor=Studio.Ink;Font=new Font("Malgun Gothic",10);AutoScaleMode=AutoScaleMode.Font;ClientSize=new Size(540,470);
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=5};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,46));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(layout);
    layout.Controls.Add(new Label{Text="어떤 기능을 찾고 있나요?",Font=new Font("Malgun Gothic",15,FontStyle.Bold),ForeColor=Studio.Ink,Dock=DockStyle.Fill},0,0);
    search=new TextBox{Dock=DockStyle.Fill,BackColor=Studio.Surface,ForeColor=Studio.Ink,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Malgun Gothic",13),AccessibleName="기능 검색"};layout.Controls.Add(search,0,1);
    results=new ListBox{Dock=DockStyle.Fill,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=42,BackColor=CardColor,ForeColor=Studio.Ink,BorderStyle=BorderStyle.None,IntegralHeight=false,AccessibleName="검색 결과"};layout.Controls.Add(results,0,2);
    info=new Label{Dock=DockStyle.Fill,ForeColor=Studio.Muted,TextAlign=ContentAlignment.MiddleLeft};layout.Controls.Add(info,0,3);var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};var go=Button("열기  Enter",150,delegate{Choose();});go.BackColor=Studio.Accent;go.ForeColor=Studio.Bg;actions.Controls.Add(go);var cancel=Button("닫기  Esc",110,delegate{DialogResult=DialogResult.Cancel;Close();});actions.Controls.Add(cancel);layout.Controls.Add(actions,0,4);
    results.DrawItem+=delegate(object sender,DrawItemEventArgs e){if(e.Index<0)return;var c=(Command)results.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;using(var brush=new SolidBrush(selected?Color.FromArgb(30,61,68):CardColor))e.Graphics.FillRectangle(brush,e.Bounds);TextRenderer.DrawText(e.Graphics,c.Name,Font,new Rectangle(e.Bounds.X+10,e.Bounds.Y+1,e.Bounds.Width-20,e.Bounds.Height-2),selected?Studio.Accent:Studio.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);};
    search.TextChanged+=delegate{Filter();};results.SelectedIndexChanged+=delegate{var c=results.SelectedItem as Command;info.Text=c==null?"일치하는 기능이 없습니다.":c.Description;};results.DoubleClick+=delegate{Choose();};KeyPreview=true;KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){DialogResult=DialogResult.Cancel;Close();e.Handled=true;}else if(e.KeyCode==Keys.Enter){Choose();e.Handled=true;e.SuppressKeyPress=true;}else if(search.Focused&&(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)&&results.Items.Count>0){results.SelectedIndex=Math.Max(0,Math.Min(results.Items.Count-1,results.SelectedIndex+(e.KeyCode==Keys.Down?1:-1)));e.Handled=true;e.SuppressKeyPress=true;}};Shown+=delegate{search.Focus();};Filter();
   }
   void Filter(){results.BeginUpdate();results.Items.Clear();foreach(var c in commands)if(CommandMatches(c,search.Text))results.Items.Add(c);results.EndUpdate();if(results.Items.Count>0)results.SelectedIndex=0;else info.Text="일치하는 기능이 없습니다.";}
   void Choose(){var c=results.SelectedItem as Command;if(c==null)return;SelectedCommand=c;DialogResult=DialogResult.OK;Close();}
  }
  sealed class Card:FlowLayoutPanel {
   public Card(){FlowDirection=FlowDirection.TopDown;WrapContents=false;BackColor=CardColor;Padding=new Padding(16);Margin=new Padding(0);AutoScroll=false;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
   protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(Studio.Bg);g.SmoothingMode=SmoothingMode.AntiAlias;var r=new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));FillRound(g,r,12,CardColor);StrokeRound(g,r,12,Border);}
  }
  internal sealed class CardGrid:Panel {
   readonly Panel canvas=new Panel();readonly List<FlowLayoutPanel> cards=new List<FlowLayoutPanel>();readonly List<bool> included=new List<bool>();readonly Dictionary<Control,int> heights=new Dictionary<Control,int>();readonly int wideGroups;bool arranging;
   internal CardGrid(List<List<Control>> groups,int wide){wideGroups=wide;Dock=DockStyle.Fill;AutoScroll=true;BackColor=Studio.Bg;canvas.Dock=DockStyle.Top;canvas.BackColor=Studio.Bg;Controls.Add(canvas);foreach(var group in groups){var f=new Card();foreach(var c in group){c.Margin=new Padding(0,2,0,7);if(c is Label){var l=(Label)c;l.BackColor=CardColor;if(IsHeading(l))l.ForeColor=Studio.Ink;}if(c is Button)c.Height=Math.Max(42,c.Height);if(c is CheckBox)c.Height=Math.Max(44,c.Height);var nested=c as FlowLayoutPanel;if(nested!=null){nested.Height=Math.Max(49,nested.Height);nested.BackColor=CardColor;foreach(Control inner in nested.Controls)if(inner is Button)inner.Height=41;}heights[c]=c.Height;f.Controls.Add(c);}cards.Add(f);included.Add(true);canvas.Controls.Add(f);}Resize+=delegate{Arrange();};VisibleChanged+=delegate{Arrange();};Arrange();}
   internal int GroupCount{get{return cards.Count;}}
   internal bool JumpTo(string title){Arrange();for(int i=0;i<cards.Count;i++){if(!included[i])continue;var heading=cards[i].Controls.Count==0?null:cards[i].Controls[0] as Label;if(heading!=null&&heading.Text==title){AutoScrollPosition=new Point(0,cards[i].Top);return true;}}return false;}
   public void SelectGroups(Func<int,bool> predicate){for(int i=0;i<cards.Count;i++){included[i]=predicate(i);cards[i].Visible=included[i];}AutoScrollPosition=Point.Empty;Arrange();}
   internal bool LayoutValid(){Arrange();for(int i=0;i<cards.Count;i++){if(!included[i])continue;var card=cards[i];if(card.Width<1||card.Height<1||card.Right>canvas.ClientSize.Width+2)return false;for(int j=i+1;j<cards.Count;j++)if(included[j]&&card.Bounds.IntersectsWith(cards[j].Bounds))return false;foreach(Control c in card.Controls)if(c.Right>card.ClientSize.Width+2||c.Bottom>card.ClientSize.Height+2)return false;}return true;}
   void Arrange(){if(arranging||ClientSize.Width<50)return;arranging=true;try{canvas.SuspendLayout();int usable=Math.Max(200,ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4),gap=14;int cols=usable>=780?2:1;int width=(usable-(cols-1)*gap)/cols;int[] y=new int[cols];for(int i=0;i<cards.Count;i++){var card=cards[i];if(!included[i])continue;bool full=i<wideGroups;int col=0;if(!full)for(int k=1;k<cols;k++)if(y[k]<y[col])col=k;int cardWidth=full?usable:width,top=full?y.Max():y[col],content=Math.Max(100,cardWidth-card.Padding.Horizontal);card.SuspendLayout();int h=card.Padding.Vertical;foreach(Control c in card.Controls){c.Width=content;var metric=c as MetricStrip;if(metric!=null)metric.ArrangeTiles();else if(c is Label){var l=(Label)c;int measured=TextRenderer.MeasureText(l.Text,l.Font,new Size(Math.Max(1,content-3),10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;l.Height=Math.Max(heights[c],measured+8);}else if(c is Switch){int measured=TextRenderer.MeasureText(c.Text,c.Font,new Size(Math.Max(1,content-58),10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;c.Height=Math.Max(heights[c],measured+12);}var flow=c as FlowLayoutPanel;if(flow!=null&&flow.Controls.Count>0&&flow.Controls.Cast<Control>().All(x=>x is Button)){int w=Math.Max(45,(content-6*flow.Controls.Count)/flow.Controls.Count);foreach(Control child in flow.Controls)child.Width=w;}h+=c.Height+c.Margin.Vertical;}card.Bounds=new Rectangle(col*(width+gap),top,cardWidth,h);card.ResumeLayout(true);if(full){for(int k=0;k<cols;k++)y[k]=top+h+gap;}else y[col]=top+h+gap;}canvas.Height=Math.Max(1,y.Max());AutoScrollMinSize=new Size(0,canvas.Height);canvas.ResumeLayout(true);}finally{arranging=false;}}
  }
 }
}
