global using System.Collections.Concurrent;
global using System.Collections.ObjectModel;
global using System.ComponentModel;
global using System.Diagnostics;
global using System.Globalization;
global using System.IO;
global using System.Net;
global using System.Net.WebSockets;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Threading.Channels;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Controls.Primitives;
global using System.Windows.Data;
global using System.Windows.Input;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Media.Imaging;
global using System.Windows.Threading;

global using StreamOverlayController.Audio;
global using StreamOverlayController.Services;
global using StreamOverlayController.Tts;
global using StreamOverlayController.UI;

// WPF típusok elsőbbsége a WinForms-szal szemben az egész projektben
global using HorizontalAlignment = System.Windows.HorizontalAlignment;
global using Orientation = System.Windows.Controls.Orientation;

// Összes Wpf* alias központilag
global using WpfBinding = System.Windows.Data.Binding;
global using WpfBrush = System.Windows.Media.Brush;
global using WpfBrushes = System.Windows.Media.Brushes;
global using WpfButton = System.Windows.Controls.Button;
global using WpfClipboard = System.Windows.Clipboard;
global using WpfColor = System.Windows.Media.Color;
global using WpfColorConverter = System.Windows.Media.ColorConverter;
global using WpfComboBox = System.Windows.Controls.ComboBox;
global using WpfControl = System.Windows.Controls.Control;
global using WpfCursors = System.Windows.Input.Cursors;
global using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
global using WpfImage = System.Windows.Controls.Image;
global using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
global using WpfListBox = System.Windows.Controls.ListBox;
global using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
global using WpfOrientation = System.Windows.Controls.Orientation;
global using WpfPanel = System.Windows.Controls.Panel;
global using WpfPath = System.Windows.Shapes.Path;
global using WpfPoint = System.Windows.Point;
global using WpfScrollBar = System.Windows.Controls.Primitives.ScrollBar;
global using WpfTextBox = System.Windows.Controls.TextBox;
global using WpfTextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;
global using WpfUserControl = System.Windows.Controls.UserControl;