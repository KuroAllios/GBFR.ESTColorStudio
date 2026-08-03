using System.ComponentModel;

namespace GBFR.EST.ColorStudio.Editor;

internal sealed class FloatSlider : UserControl
{
    private readonly TrackBar _track = new() { Dock = DockStyle.Fill, Minimum = 0, Maximum = 1000, TickStyle = TickStyle.None };
    private readonly NumericUpDown _number = new() { Dock = DockStyle.Right, Width = 105 };
    private bool _changing;
    public event EventHandler? ValueChanged;
    public float Minimum { get; }
    public float Maximum { get; }
    public bool Logarithmic { get; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float Value { get => (float)_number.Value; set { _changing=true; _number.Value=Clamp(value); _track.Value=ToTrack(value); _changing=false; } }

    public FloatSlider(float minimum,float maximum,float increment,int decimals,bool logarithmic=false)
    {
        Minimum=minimum;Maximum=maximum;Logarithmic=logarithmic;Height=32;Dock=DockStyle.Fill;
        _number.Minimum=(decimal)minimum;_number.Maximum=(decimal)maximum;_number.Increment=(decimal)increment;_number.DecimalPlaces=decimals;
        Controls.Add(_track);Controls.Add(_number);
        _track.ValueChanged+=(_,_)=>{if(_changing)return;_changing=true;_number.Value=Clamp(FromTrack(_track.Value));_changing=false;ValueChanged?.Invoke(this,EventArgs.Empty);};
        _number.ValueChanged+=(_,_)=>{if(_changing)return;_changing=true;_track.Value=ToTrack((float)_number.Value);_changing=false;ValueChanged?.Invoke(this,EventArgs.Empty);};
    }
    public void SetToolTip(ToolTip tips,string text){tips.SetToolTip(this,text);tips.SetToolTip(_track,text);tips.SetToolTip(_number,text);}
    private decimal Clamp(float value)=>Math.Clamp((decimal)value,_number.Minimum,_number.Maximum);
    private int ToTrack(float value){double t=Logarithmic?Math.Log(1+Math.Max(0,value-Minimum))/Math.Log(1+Maximum-Minimum):(value-Minimum)/(Maximum-Minimum);return Math.Clamp((int)Math.Round(t*1000),0,1000);}
    private float FromTrack(int value){double t=value/1000d;return Logarithmic?Minimum+(float)(Math.Exp(t*Math.Log(1+Maximum-Minimum))-1):Minimum+(Maximum-Minimum)*(float)t;}
}

internal sealed class FloatRangeSlider : UserControl
{
    private readonly RangeBar _bar;
    private readonly NumericUpDown _low = new() { Width=100 }, _high = new() { Width=100 };
    private bool _changing;
    public event EventHandler? ValueChanged;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float LowerValue { get=>(float)_low.Value;set{_changing=true;_low.Value=Clamp(_low,value);_bar.Lower=ToUnit(value);_changing=false;Invalidate();} }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float UpperValue { get=>(float)_high.Value;set{_changing=true;_high.Value=Clamp(_high,value);_bar.Upper=ToUnit(value);_changing=false;Invalidate();} }
    public float Minimum { get; }
    public float Maximum { get; }
    public bool Logarithmic { get; }

    public FloatRangeSlider(float minimum,float maximum,float increment,int decimals,bool logarithmic=false)
    {
        Minimum=minimum;Maximum=maximum;Logarithmic=logarithmic;Dock=DockStyle.Fill;Height=54;
        foreach(var n in new[]{_low,_high}){n.Minimum=(decimal)minimum;n.Maximum=(decimal)maximum;n.Increment=(decimal)increment;n.DecimalPlaces=decimals;}
        _bar=new RangeBar{Dock=DockStyle.Fill};
        var numbers=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=27,FlowDirection=FlowDirection.LeftToRight,WrapContents=false};numbers.Controls.Add(_low);numbers.Controls.Add(new Label{Text="to",AutoSize=true,Padding=new Padding(4,5,4,0)});numbers.Controls.Add(_high);
        Controls.Add(_bar);Controls.Add(numbers);
        _bar.RangeChanged+=(_,_)=>{if(_changing)return;_changing=true;_low.Value=Clamp(_low,FromUnit(_bar.Lower));_high.Value=Clamp(_high,FromUnit(_bar.Upper));_changing=false;ValueChanged?.Invoke(this,EventArgs.Empty);};
        _low.ValueChanged+=(_,_)=>NumberChanged(true);_high.ValueChanged+=(_,_)=>NumberChanged(false);
    }
    public void SetToolTip(ToolTip tips,string text){tips.SetToolTip(this,text);tips.SetToolTip(_bar,text);tips.SetToolTip(_low,text);tips.SetToolTip(_high,text);}
    private void NumberChanged(bool lower){if(_changing)return;_changing=true;if(_low.Value>_high.Value){if(lower)_high.Value=_low.Value;else _low.Value=_high.Value;}_bar.Lower=ToUnit((float)_low.Value);_bar.Upper=ToUnit((float)_high.Value);_changing=false;_bar.Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}
    private decimal Clamp(NumericUpDown box,float value)=>Math.Clamp((decimal)value,box.Minimum,box.Maximum);
    private float ToUnit(float value)=>Logarithmic?(float)(Math.Log(1+Math.Max(0,value-Minimum))/Math.Log(1+Maximum-Minimum)):(value-Minimum)/(Maximum-Minimum);
    private float FromUnit(float unit)=>Logarithmic?Minimum+(float)(Math.Exp(unit*Math.Log(1+Maximum-Minimum))-1):Minimum+(Maximum-Minimum)*unit;

    private sealed class RangeBar : Control
    {
        public float Lower,Upper=1;public event EventHandler? RangeChanged;private int _drag;
        public RangeBar(){DoubleBuffered=true;Cursor=Cursors.Hand;Height=25;}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);int left=10,right=Math.Max(left+1,Width-10),y=Height/2;using var track=new Pen(Color.Silver,5);using var active=new Pen(Color.MediumSeaGreen,5);e.Graphics.DrawLine(track,left,y,right,y);int lx=left+(int)((right-left)*Lower),ux=left+(int)((right-left)*Upper);e.Graphics.DrawLine(active,lx,y,ux,y);e.Graphics.FillEllipse(Brushes.White,lx-7,y-7,14,14);e.Graphics.DrawEllipse(Pens.DimGray,lx-7,y-7,14,14);e.Graphics.FillEllipse(Brushes.White,ux-7,y-7,14,14);e.Graphics.DrawEllipse(Pens.DimGray,ux-7,y-7,14,14);}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);float u=At(e.X);_drag=Math.Abs(u-Lower)<=Math.Abs(u-Upper)?1:2;MoveThumb(u);}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(e.Button==MouseButtons.Left)MoveThumb(At(e.X));}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);_drag=0;}
        private float At(int x)=>Math.Clamp((x-10f)/Math.Max(1,Width-20),0,1);
        private void MoveThumb(float value){if(_drag==1)Lower=Math.Min(value,Upper);else if(_drag==2)Upper=Math.Max(value,Lower);Invalidate();RangeChanged?.Invoke(this,EventArgs.Empty);}
    }
}
