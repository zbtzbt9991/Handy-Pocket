using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Runtime.InteropServices;

// Use WPF's standard MenuItem input, command and automation behaviour. Only
// replace the visual tree. The shadow is on a separate layer to keep type sharp.
internal static class PocketMenus
{
    const string Chrome = @"
      <Grid Margin='11,8,11,14' SnapsToDevicePixels='True'>
        <Border CornerRadius='13' Background='#FFFFFF' IsHitTestVisible='False'>
          <Border.Effect>
            <DropShadowEffect Color='#1D3660' Direction='270' Opacity='.19' BlurRadius='13' ShadowDepth='3'/>
          </Border.Effect>
        </Border>
        <Border x:Name='Surface' Background='#FFFFFF' CornerRadius='13'
                BorderBrush='#DFE6F1' BorderThickness='1' Padding='6'>
          <ScrollViewer CanContentScroll='False' VerticalScrollBarVisibility='Auto'
                        HorizontalScrollBarVisibility='Disabled' Focusable='False' MaxHeight='{Binding MaxHeight,RelativeSource={RelativeSource TemplatedParent}}'>
            <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle' KeyboardNavigation.TabNavigation='Cycle'/>
          </ScrollViewer>
        </Border>
      </Grid>";
    const string Head = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='";
    static readonly ControlTemplate Panel = (ControlTemplate)XamlReader.Parse(Head+"ContextMenu'>"+Chrome+"</ControlTemplate>");
    static readonly ControlTemplate Rule = (ControlTemplate)XamlReader.Parse(Head+@"Separator'>
        <Border Margin='9,5' Height='1' Background='#E5EBF4'/></ControlTemplate>");
    static readonly ControlTemplate Row = (ControlTemplate)XamlReader.Parse(Head+@"MenuItem'>
      <Grid>
        <Border x:Name='Row' CornerRadius='8' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' Padding='9,0' MinHeight='36' Margin='0,1'>
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='18'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <Viewbox Width='17' Height='17'>
              <Grid Width='24' Height='24'>
                <Path Data='{Binding Icon, RelativeSource={RelativeSource TemplatedParent}}'
                      Stroke='{TemplateBinding Foreground}' StrokeLineJoin='Round' StrokeThickness='1.85'
                      StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>
              </Grid>
            </Viewbox>
            <ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True'
                VerticalAlignment='Center' Margin='10,0,10,0' TextElement.Foreground='{TemplateBinding Foreground}'/>
            <Grid Grid.Column='2' MinWidth='14'>
              <TextBlock x:Name='Key' Text='{TemplateBinding InputGestureText}' Foreground='#65768F'
                         FontSize='12' VerticalAlignment='Center' HorizontalAlignment='Right'/>
              <Path x:Name='Tick' Data='M1 6L5 10L13 2' Visibility='Collapsed' Stroke='#3165EF' StrokeThickness='2'
                    StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
                    Width='14' Height='12' VerticalAlignment='Center'/>
              <Path x:Name='Arrow' Data='M4 2L9 7L4 12' Visibility='Collapsed' Stroke='{TemplateBinding Foreground}'
                    StrokeThickness='1.7' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
                    Width='14' Height='14' VerticalAlignment='Center'/>
            </Grid>
          </Grid>
        </Border>
        <Popup x:Name='PART_Popup' Placement='Right' HorizontalOffset='-9' VerticalOffset='-13'
            AllowsTransparency='True' Focusable='False'
            IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>"
        +Chrome+@"
        </Popup>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='HasItems' Value='True'><Setter TargetName='Arrow' Property='Visibility' Value='Visible'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='Tick' Property='Visibility' Value='Visible'/>
          <Setter TargetName='Row' Property='Background' Value='#F1F5FF'/>
          <Setter Property='Foreground' Value='#275ADA'/>
        </Trigger>
        <Trigger Property='IsHighlighted' Value='True'>
          <Setter TargetName='Row' Property='Background' Value='#E9F0FF'/>
          <Setter Property='Foreground' Value='#2456D8'/>
          <Setter TargetName='Key' Property='Foreground' Value='#4169CA'/>
        </Trigger>
        <Trigger Property='IsSubmenuOpen' Value='True'>
          <Setter TargetName='Row' Property='Background' Value='#E9F0FF'/>
          <Setter Property='Foreground' Value='#2456D8'/>
        </Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'>
          <Setter TargetName='Row' Property='BorderBrush' Value='#86A8FA'/>
        </Trigger>
        <Trigger Property='Tag' Value='danger'>
          <Setter Property='Foreground' Value='#BB3F50'/>
        </Trigger>
        <MultiTrigger>
          <MultiTrigger.Conditions>
            <Condition Property='Tag' Value='danger'/><Condition Property='IsHighlighted' Value='True'/>
          </MultiTrigger.Conditions>
          <Setter TargetName='Row' Property='Background' Value='#FFF0F1'/>
          <Setter Property='Foreground' Value='#B32D40'/>
        </MultiTrigger>
        <Trigger Property='IsEnabled' Value='False'>
          <Setter TargetName='Row' Property='Opacity' Value='0.45'/>
          <Setter TargetName='Row' Property='Background' Value='Transparent'/>
          <Setter Property='Cursor' Value='Arrow'/>
        </Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>");
    static readonly Style RowStyle = MakeStyle();
    public static void ConfigureToolTips(){
        var style=new Style(typeof(ToolTip));
        var tooltip=(ControlTemplate)XamlReader.Parse(Head+@"ToolTip'>
            <Grid Margin='6,4,6,8'>
              <Border Background='White' CornerRadius='8' IsHitTestVisible='False'>
                <Border.Effect><DropShadowEffect Color='#1D3660' Direction='270' Opacity='.15' BlurRadius='8' ShadowDepth='2'/></Border.Effect>
              </Border>
              <Border Background='White' CornerRadius='8' BorderBrush='#DFE6F1' BorderThickness='1' Padding='10,6'>
                <ContentPresenter VerticalAlignment='Center' TextElement.Foreground='#253958'/>
              </Border>
            </Grid></ControlTemplate>");
        style.Setters.Add(new Setter(Control.TemplateProperty,tooltip));
        style.Setters.Add(new Setter(Control.FontFamilyProperty,U.Font));
        style.Setters.Add(new Setter(Control.FontSizeProperty,12.0));
        style.Setters.Add(new Setter(ToolTip.HasDropShadowProperty,false));
        Application.Current.Resources[typeof(ToolTip)]=style;
    }
    static Style MakeStyle(){
        var s=new Style(typeof(MenuItem));
        s.Setters.Add(new Setter(Control.TemplateProperty,Row));
        s.Setters.Add(new Setter(Control.ForegroundProperty,U.B(U.Ink)));
        s.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        s.Setters.Add(new Setter(FrameworkElement.CursorProperty,Cursors.Hand));
        s.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty,null));
        s.Setters.Add(new Setter(FrameworkElement.MinWidthProperty,130.0));
        return s;
    }
    public static ContextMenu Create(double width=196){
        var menu=new ContextMenu{
            FontFamily=U.Font,FontSize=14,Foreground=U.B(U.Ink),FontWeight=FontWeights.Normal,
            Background=Brushes.Transparent,Padding=new Thickness(0),BorderThickness=new Thickness(0),
            SnapsToDevicePixels=true,UseLayoutRounding=true,HasDropShadow=false,
            Placement=PlacementMode.MousePoint,Template=Panel,MinWidth=width+22,
            MaxHeight=Math.Max(195,SystemParameters.WorkArea.Height-46),
            HorizontalOffset=-9, VerticalOffset=-6
        };
        menu.Resources.Add(typeof(ScrollBar),U.ScrollStyle());
        TextOptions.SetTextFormattingMode(menu,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(menu,TextRenderingMode.Auto);
        return menu;
    }
    public static MenuItem Add(ItemsControl parent,string label,string icon,Action onClick=null,
                               string key="",bool tick=false,bool danger=false){
        var item=new MenuItem{Header=label,Icon=U.IconData(icon),Style=RowStyle,
                IsChecked=tick,InputGestureText=key,Tag=danger?"danger":null};
        AutomationProperties.SetName(item,label);
        if(onClick!=null)item.Click+=delegate(object sender,RoutedEventArgs e){
            if(e.OriginalSource!=item)return;
            e.Handled=true;onClick();
        };
        parent.Items.Add(item);
        return item;
    }
    public static void Line(ItemsControl parent){
        parent.Items.Add(new Separator{Template=Rule,Margin=new Thickness(0),Padding=new Thickness(0),Height=11});
    }
    public static void Open(ContextMenu menu,FrameworkElement target,bool rightAlign=true){
        menu.PlacementTarget=target;
        menu.Placement=PlacementMode.Custom;
        menu.HorizontalOffset=menu.VerticalOffset=0;
        menu.CustomPopupPlacementCallback=delegate(Size popup,Size anchor,Point offset){
            double near=rightAlign?anchor.Width-popup.Width+11:-11;
            double far=rightAlign?-11:anchor.Width-popup.Width+11;
            return new[]{
              new CustomPopupPlacement(new Point(near,anchor.Height-3),PopupPrimaryAxis.Horizontal),
              new CustomPopupPlacement(new Point(near,9-popup.Height),PopupPrimaryAxis.Horizontal),
              new CustomPopupPlacement(new Point(far,anchor.Height-3),PopupPrimaryAxis.Horizontal),
              new CustomPopupPlacement(new Point(far,9-popup.Height),PopupPrimaryAxis.Horizontal)};
        };
        var button=target as Button;
        if(button!=null){
            Brush previous=button.Background;
            button.Background=U.B(U.Pale);
            menu.Closed+=delegate{button.Background=previous;};
        }
        menu.IsOpen=true;
    }
    public static void ForText(TextBox input){
        var menu=Create(180);
        Action<string,string,RoutedUICommand,string> command=(name,icon,action,key)=>{
            var item=Add(menu,name,icon,null,key);item.CommandTarget=input;item.Command=action;
        };
        command("撤销","undo",ApplicationCommands.Undo,"Ctrl+Z");
        command("重做","redo",ApplicationCommands.Redo,"Ctrl+Y");
        Line(menu);
        command("剪切","cut",ApplicationCommands.Cut,"Ctrl+X");
        command("复制","copy",ApplicationCommands.Copy,"Ctrl+C");
        // Binding ApplicationCommands.Paste asks Windows for clipboard data
        // while building the window. Defer that request to an explicit click.
        Add(menu,"粘贴","paste",()=>{
            try{input.Paste();}
            catch(ExternalException){System.Media.SystemSounds.Beep.Play();}
            catch(UnauthorizedAccessException){System.Media.SystemSounds.Beep.Play();}
        },"Ctrl+V");
        Line(menu);
        command("全选","select",ApplicationCommands.SelectAll,"Ctrl+A");
        input.ContextMenu=menu;
    }
}
