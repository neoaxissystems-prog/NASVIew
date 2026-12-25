// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

public partial class Viewer {
 const string Accent="#7615E9",Navy="#121836",Lilac="#D5C0FF",Hover="#423267";
 static void SettingsTheme(Window window,Button save){
  if(SystemParameters.HighContrast)return;
  var theme=(ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <SolidColorBrush x:Key='Purple' Color='#7615E9'/>
 <SolidColorBrush x:Key='{x:Static SystemColors.HighlightBrushKey}' Color='#7615E9'/>
 <SolidColorBrush x:Key='{x:Static SystemColors.InactiveSelectionHighlightBrushKey}' Color='#E8DCFF'/>
 <Style TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='CheckBox'>
    <DockPanel Background='Transparent' SnapsToDevicePixels='True'>
     <Border Name='Box' Width='16' Height='16' Background='White' CornerRadius='3' BorderThickness='1' BorderBrush='#887D9D' VerticalAlignment='Center'>
      <Path Name='Mark' Visibility='Collapsed' Data='M 1 5 L 4 8 L 10 1' HorizontalAlignment='Center' VerticalAlignment='Center' Stroke='White' StrokeThickness='2' StrokeLineJoin='Round'/>
     </Border>
     <ContentPresenter Margin='9,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
    </DockPanel>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='{StaticResource Purple}'/></Trigger>
     <Trigger Property='IsChecked' Value='True'>
      <Setter TargetName='Box' Property='Background' Value='{StaticResource Purple}'/>
      <Setter TargetName='Box' Property='BorderBrush' Value='{StaticResource Purple}'/>
      <Setter TargetName='Mark' Property='Visibility' Value='Visible'/>
     </Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='Button'>
  <Setter Property='Background' Value='White'/><Setter Property='Foreground' Value='#38235C'/>
  <Setter Property='BorderBrush' Value='#C9BDE0'/><Setter Property='BorderThickness' Value='1'/>
  <Setter Property='Cursor' Value='Hand'/><Setter Property='Padding' Value='6,3'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='Button'>
    <Border Name='Body' CornerRadius='5' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Padding='{TemplateBinding Padding}'>
     <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Body' Property='BorderBrush' Value='{StaticResource Purple}'/></Trigger>
     <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='.8'/></Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='TextBox'>
  <Setter Property='SelectionBrush' Value='{StaticResource Purple}'/>
  <Setter Property='CaretBrush' Value='{StaticResource Purple}'/>
  <Setter Property='BorderBrush' Value='#B9B0CE'/>
  <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='{StaticResource Purple}'/></Trigger></Style.Triggers>
 </Style>
</ResourceDictionary>");
  window.Resources.MergedDictionaries.Add(theme);
  save.MouseEnter+=(s,e)=>save.Background=Paint("#620EC9");
  save.MouseLeave+=(s,e)=>save.Background=Paint(Accent);
 }
}
