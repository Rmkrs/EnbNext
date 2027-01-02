using System.Numerics;
using EnbNext.Presentation;
namespace EnbNext.Engine;

/// <summary>What the editor shows, for whoever draws it.</summary>
internal sealed partial class EnbUiLayoutEditor
{
    /// <summary>A button, a plate (one with a label only lays that over what lies there), or a slider that stands at <paramref name="Slider"/>, 0 to 1.</summary>
    internal readonly record struct Piece(EnbUiRect Bounds,string Label,bool Button,bool Heading,bool Hover,bool Pressed,bool Enabled,bool Ellipsis,double? Slider=null);

    /// <summary>Everything from the back to the front; the question about a profile comes with <paramref name="dialog"/>.</summary>
    internal void Lay(Action<Piece> put,Action? dialog)
    {
        double u=Unit;int toolOwner=-1;
        void Control(EnbUiRect rect,string label,bool button=true,bool heading=false,bool selected=false,bool enabled=true,bool ellipsis=false)
        {
            bool hover=button&&enabled&&!ConfirmDelete&&rect.Contains(Pointer)&&(toolOwner==4||(Managing?toolOwner==3:ToolAt(Pointer)==toolOwner));
            put(new(rect,label,button,heading,hover,selected&&!hover||hover&&Pressed,enabled,ellipsis));
        }
        foreach(var pair in Groups)
        {
            var r=ScaleBar(pair.Key);Control(r,"",false);
            Control(DragHandle(pair.Key),$"{Layout.Placement(pair.Key).Scale*100:0}%",false);
            Control(ScaleAction(pair.Key,false),"-");Control(ScaleAction(pair.Key,true),"+");Control(ResetAction(pair.Key),"R",enabled:!Layout.Locked);
            if(HasOptions(pair.Key))Control(OptionsAction(pair.Key),"Options",selected:OptionsOpen==pair.Key);
        }
        // The open panel's layout options under its scale bar, each with its state.
        foreach(var (key,label,_,row) in OptionRows())if(IsSlider(key))
        {
            double level=Layout.Level(key);var track=SliderIn(row);
            Control(row,"");Control(new(row.X+4*u,row.Y,track.X-row.X-8*u,row.Height),$"{label}: {level*100:0}%",false);
            put(new(track,"",false,false,false,false,true,false,level));
        }
        else Control(row,label+": "+(Layout.Option(key)?"On":"Off"),selected:Layout.Option(key));
        foreach(int tool in ToolOrder)
        {
            if(!ToolVisible(tool))continue;toolOwner=tool;var t=ToolRect(tool);Control(t,"",false);
            Control(new(t.X+24*u,t.Y+12*u,t.Width-(tool==0?48:84)*u,30*u),tool==0?"Edit mode - "+(Layout.Docked?"Docked":"Space / Planets"):tool==1?"Panels":"Grid",false,true);
            if(tool==0)
            {
                Control(new(t.X+24*u,t.Y+50*u,t.Width-356*u,34*u),(Layout.Selected?.Name??"Default (locked)")+"  v",ellipsis:true);
                Control(Action(10),"Manage");Control(Action(4),"Save");Control(Action(5),"Cancel");
                Control(Action(13),"Panels",selected:PanelsOpen);Control(Action(14),"Grid",selected:GridToolsOpen);
                Control(new(t.X+24*u,t.Bottom-32*u,t.Width-48*u,20*u),Message.Length>0?Message:Layout.Locked?"Default is locked. Use Manage to make a profile.":"Drag panels or percentages to move. R resets.",false);
            }
            else if(tool==1)
            {
                Control(Action(19),"X");
                for(int row=0;row<Elements.Length;row++)
                {var group=Elements[row];Control(ElementRow(row),ElementName(group),selected:Layout.Visible(group));}
            }
            else
            {
                Control(Action(20),"X");Control(Action(15),"Show grid",selected:GridVisible);Control(Action(16),"Snap to grid",selected:SnapToGrid);
                Control(new(t.X+58*u,t.Y+152*u,t.Width-116*u,34*u),GridSpacing+" px",false);
                Control(Action(17),"-",enabled:GridSpacing>8);Control(Action(18),"+",enabled:GridSpacing<64);
                Control(new(t.X+24*u,t.Y+200*u,t.Width-48*u,20*u),"Hold Shift to bypass snapping.",false);
            }
        }
        if(Managing)
        {
            toolOwner=3;var m=Manager;Control(m,"",false);
            Control(new(m.X+24*u,m.Y+12*u,m.Width-48*u,30*u),"Manage profiles",false,true);
            Control(Action(0),(Layout.Selected?.Name??"Default (locked)")+"  v",ellipsis:true);
            Control(Action(1),"New");Control(Action(2),"Duplicate");
            Control(Action(3),"Rename",enabled:!Layout.Locked);
            Control(Action(11),"Delete",enabled:!Layout.Locked);
            if(Naming!=0){Control(Action(8),Name+"|");Control(Action(9),"Apply");}
            Control(new(m.X+24*u,m.Bottom-90*u,m.Width-48*u,24*u),Message.Length>0?Message:Layout.Locked?"Default cannot be renamed or deleted.":"Save the layout to keep profile changes.",false);
            Control(Action(12),"Done");
        }
        dialog?.Invoke();
        if(Dropdown){toolOwner=4;for(int row=0;row<ProfileRows;row++)Control(ProfileRow(row),ProfileName(row+ProfileScroll),ellipsis:true);}
    }

    /// <summary>What is said about the place under the mouse.</summary>
    internal string? Tip()
    {
        string? tip=null;
        if(!Dropdown&&!Dragging&&sliding is null&&!ConfirmDelete)
        {
            for(int i=0;i<=20;i++)if(ActiveAction(i)&&ActionTool(i)==(Managing?3:ToolAt(Pointer))&&Action(i).Contains(Pointer))tip=i switch {
                0=>"Select a saved layout. Default is locked.",1=>"Create a profile from Default.",2=>"Copy this profile, including both scenes.",3=>"Rename the selected profile.",4=>"Save all changes and leave edit mode.",5=>"Discard changes and leave edit mode.",8=>"Ctrl+A clears the name; Enter applies it.",9=>"Apply this profile name.",10=>"Create, duplicate, rename or delete profiles.",11=>"Delete the selected profile. Default cannot be deleted.",12=>"Return to layout editing.",13=>"Show or hide the Panels tool.",14=>"Show or hide the Grid tool.",15=>"Show grid guides behind the UI.",16=>"Snap a moved panel to the grid. Hold Shift to bypass.",17 or 18=>"Change grid spacing in screen pixels.",19 or 20=>"Hide this tool. Reopen it from Edit mode.",_=>null};
            if(!Managing&&tip is null)
            {
                if(ToolAt(Pointer)==1)for(int row=0;row<Elements.Length;row++)if(ElementRow(row).Contains(Pointer))tip="Show or hide "+ElementName(Elements[row])+" during editing only.";
                if(tip is null&&ToolAt(Pointer)<0)foreach(var (key,_,optionTip,row) in OptionRows())if(row.Contains(Pointer))tip=optionTip+" Applies to every profile."+(!EnbOwnHud.HasRoomFor(key,Layout.Wide)?"\nThere is no room for it on this screen.":"");
                if(tip is null&&ToolAt(Pointer)<0)foreach(var pair in Groups)if(HasOptions(pair.Key)&&OptionsAction(pair.Key).Contains(Pointer))tip="Layout options for "+ElementName(pair.Key)+".";
                if(tip is null&&ToolAt(Pointer)<0)foreach(var pair in Groups)if(ScaleBar(pair.Key).Contains(Pointer))tip=Layout.Locked?"Default is locked. Make a profile in Manage first.":ResetAction(pair.Key).Contains(Pointer)?"Reset "+pair.Key+" to its original position and 100% size.":"Resize "+pair.Key+" with - / +. Drag the percentage to move.";
                if(tip is null&&ToolAt(Pointer)>=0)tip="Drag this title to move the tool window.";
            }
        }
        return tip;
    }

    /// <summary>The grid and the outline of each part, in pixels, cut where the tools and windows lie.</summary>
    internal void Lines(int width,int height,double scale,EnbUiRect question,Action<Vector4,uint> fill)
    {
        // The grid leaves out the tools, the open profile rows, the manager, the delete confirmation, the windows and
        // their scale bars.
        var excluded=new List<Vector4>();
        foreach(int tool in ToolOrder)if(ToolVisible(tool))excluded.Add(Box(ToolRect(tool),scale));
        if(Dropdown)for(int row=0;row<ProfileRows;row++)excluded.Add(Box(ProfileRow(row),scale));
        if(Managing)excluded.Add(Box(Manager,scale));
        if(ConfirmDelete)excluded.Add(Box(question,scale));
        int outside=excluded.Count;
        if(GridVisible)
        {
            foreach(var pair in Groups){excluded.Add(Box(Layout.Apply(pair.Key,pair.Value),scale));excluded.Add(Box(ScaleBar(pair.Key),scale));}
            double step=GridSpacing;
            for(double x=step;x<width;x+=step)Vertical((float)x,0x376eaac3);
            for(double y=step;y<height;y+=step)Horizontal((float)y,0x376eaac3);
            Vertical(width/2f,0x7d91d2eb);Horizontal(height/2f,0x7d91d2eb);
        }
        excluded.RemoveRange(outside,excluded.Count-outside);
        foreach(var pair in Groups)
        {
            var r=Box(Layout.Apply(pair.Key,pair.Value),scale);uint colour=pair.Key==Selected?0xffffd700:0xff40e0d0;
            Outline(r,colour);
        }
        void Outline(Vector4 r,uint colour)
        {
            float s=MathF.Max(1,(float)scale);
            Segments(new(r.X,r.Y,r.Z,r.Y+s),colour,false);Segments(new(r.X,r.W-s,r.Z,r.W),colour,false);
            Segments(new(r.X,r.Y,r.X+s,r.W),colour,true);Segments(new(r.Z-s,r.Y,r.Z,r.W),colour,true);
        }
        void Vertical(float x,uint colour)=>Segments(new(x,0,x+1,height),colour,true);
        void Horizontal(float y,uint colour)=>Segments(new(0,y,width,y+1),colour,false);
        // A line drawn where no excluded rectangle covers it.
        void Segments(Vector4 line,uint colour,bool vertical)
        {
            float from=vertical?line.Y:line.X,to=vertical?line.W:line.Z;
            Span<(float,float)> cuts=stackalloc (float,float)[excluded.Count];int count=0;
            foreach(var e in excluded)
            {
                bool crosses=vertical?line.X<e.Z&&line.Z>e.X:line.Y<e.W&&line.W>e.Y;
                if(crosses)cuts[count++]=vertical?(e.Y,e.W):(e.X,e.Z);
            }
            cuts[..count].Sort((a,b)=>a.Item1.CompareTo(b.Item1));
            float at=from;
            for(int i=0;i<count&&at<to;i++){if(cuts[i].Item1>at)Piece(at,MathF.Min(cuts[i].Item1,to));at=MathF.Max(at,cuts[i].Item2);}
            if(at<to)Piece(at,to);
            void Piece(float a,float b)=>fill(vertical?new(line.X,a,line.Z,b):new(a,line.Y,b,line.W),colour);
        }
        static Vector4 Box(EnbUiRect r,double scale)=>new((float)(r.X*scale),(float)(r.Y*scale),(float)(r.Right*scale),(float)(r.Bottom*scale));
    }
}
