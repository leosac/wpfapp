using Leosac.WpfApp;
using Leosac.WpfApp.Abstractions;
using Leosac.WpfApp.Controls;
using Leosac.WpfApp.Domain;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Layout;
using MaterialDesignThemes.Wpf;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace WpfApp.Tests;

[TestClass]
[DoNotParallelize]
public sealed class BehaviorTests
{
    [TestMethod]
    public void NavItem_LazilyCreatesContentAndAppliesDataContext()
    {
        RunOnSta(() =>
        {
            var context = new object();
            var item = new NavItem("Settings", typeof(ContentControl), "settings", context);

            Assert.AreEqual("Settings", item.Name);
            Assert.AreEqual("settings", item.Icon);
            Assert.AreSame(context, item.DataContext);
            Assert.IsNull(item.StickyHeaderSupport);
            Assert.AreEqual(ScrollBarVisibility.Auto, item.HorizontalScrollBarVisibilityRequirement);
            Assert.AreEqual(ScrollBarVisibility.Auto, item.VerticalScrollBarVisibilityRequirement);
            Assert.AreEqual(new Thickness(16), item.MarginRequirement);

            var content = (ContentControl)item.Content!;
            Assert.AreSame(context, content.DataContext);
            Assert.AreSame(content, item.Content);
        });
    }

    [TestMethod]
    public void NavItem_UpdatesRequirementsAndExposesStickyHeaderSupport()
    {
        RunOnSta(() =>
        {
            var context = new StickyHeaderViewModel();
            var item = new NavItem("Home", typeof(ContentControl), "home", context);
            var changed = new List<string?>();
            item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            item.HorizontalScrollBarVisibilityRequirement = ScrollBarVisibility.Hidden;
            item.VerticalScrollBarVisibilityRequirement = ScrollBarVisibility.Disabled;
            item.MarginRequirement = new Thickness(2, 3, 4, 5);
            item.HorizontalScrollBarVisibilityRequirement = ScrollBarVisibility.Hidden;

            Assert.AreSame(context, item.StickyHeaderSupport);
            Assert.IsFalse(context.SupportsStickyHeader);
            Assert.IsFalse(context.IsStickyHeaderVisible);
            CollectionAssert.AreEqual(new[]
            {
                nameof(item.HorizontalScrollBarVisibilityRequirement),
                nameof(item.VerticalScrollBarVisibilityRequirement),
                nameof(item.MarginRequirement)
            }, changed);
        });
    }

    [TestMethod]
    public void CommandReference_DelegatesExecutionAndTracksCanExecuteChanges()
    {
        var command = new TestCommand(canExecute: true);
        var reference = new CommandReference();
        var notifications = 0;
        reference.CanExecuteChanged += (_, _) => notifications++;
        reference.Command = command;

        Assert.IsTrue(reference.CanExecute("parameter"));
        reference.Execute("parameter");
        Assert.AreEqual("parameter", command.LastParameter);
        command.RaiseCanExecuteChanged();
        Assert.AreEqual(1, notifications);

        var replacement = new TestCommand(canExecute: false);
        reference.Command = replacement;
        command.RaiseCanExecuteChanged();
        Assert.AreEqual(1, notifications);
        replacement.RaiseCanExecuteChanged();
        Assert.AreEqual(2, notifications);
        Assert.IsFalse(reference.CanExecute(null));
    }

    [TestMethod]
    public void CommandGroup_CombinesExecutionAndChildNotifications()
    {
        var group = new CommandGroup();
        var first = new TestCommand(canExecute: true);
        var second = new TestCommand(canExecute: true);
        var firstReference = new CommandReference { Command = first };
        var secondReference = new CommandReference { Command = second };
        var notifications = 0;
        group.CanExecuteChanged += (_, _) => notifications++;

        Assert.IsTrue(group.CanExecute("input"));
        group.Add(firstReference);
        group.Add(secondReference);
        Assert.IsTrue(group.CanExecute("input"));
        first.RaiseCanExecuteChanged();
        Assert.IsTrue(notifications > 0);
        group.Execute("input");
        Assert.AreEqual("input", first.LastParameter);
        Assert.AreEqual("input", second.LastParameter);

        second.CanExecuteResult = false;
        Assert.IsFalse(group.CanExecute("input"));
        group.Remove(secondReference);
        Assert.IsTrue(group.CanExecute("input"));
        var notificationsAfterRemoval = notifications;
        second.RaiseCanExecuteChanged();
        Assert.AreEqual(notificationsAfterRemoval, notifications);
    }

    [TestMethod]
    public void NotifyAppender_FormatsMessagesTrimsLinesAndClearsNotifications()
    {
        var appender = new TestNotifyAppender { Layout = new PatternLayout("%message") };
        appender.ActivateOptions();
        appender.MaxLines = 2;
        var propertyChanges = new List<string?>();
        appender.PropertyChanged += (_, e) => propertyChanges.Add(e.PropertyName);

        appender.AppendMessage("one");
        appender.AppendMessage("two");
        appender.AppendMessage("three");

        CollectionAssert.AreEqual(new[] { "two", "three" }, appender.NotificationLines.ToArray());
        Assert.AreEqual($"two{Environment.NewLine}three", appender.Notification);
        Assert.IsTrue(propertyChanges.Contains(nameof(NotifyAppender.Notification)));

        appender.AppendException("failure", new InvalidOperationException("details"));
        Assert.IsTrue(appender.NotificationLines.Any(line => line.Contains("InvalidOperationException: details", StringComparison.Ordinal)));
        Assert.IsNull(NotifyAppender.Appender);

        appender.ClearNotifications();
        Assert.AreEqual(0, appender.NotificationLines.Count);
        Assert.AreEqual(string.Empty, appender.Notification);
    }

    [TestMethod]
    public void NotifyAppender_FindsConfiguredAppender()
    {
        var repository = (log4net.Repository.Hierarchy.Hierarchy)LogManager.GetRepository(typeof(NotifyAppender).Assembly);
        var appender = new NotifyAppender { Name = "test-notifications" };
        repository.Root.AddAppender(appender);
        try
        {
            LogManager.GetLogger(typeof(NotifyAppender));
            Assert.AreSame(appender, NotifyAppender.Appender);
        }
        finally
        {
            repository.Root.RemoveAppender(appender);
        }
    }

    [TestMethod]
    public void NotifyAppender_UpdatesMaxLinesOnlyWhenChanged()
    {
        var appender = new NotifyAppender();
        var notifications = 0;
        appender.PropertyChanged += (_, _) => notifications++;

        appender.MaxLines = 100;
        appender.MaxLines = 50;

        Assert.AreEqual(1, notifications);
        Assert.AreEqual(50, appender.MaxLines);
    }

    [TestMethod]
    public void LogConsoleViewModel_InitializesOptionsAndClearCommandClearsLog()
    {
        var viewModel = new LogConsoleWindowViewModel
        {
            Log = new NotifyAppender()
        };
        viewModel.Log.NotificationLines.Add("entry");

        CollectionAssert.AreEqual(new[] { 8, 9, 10, 12, 14, 16 }, viewModel.FontSizes.ToArray());
        CollectionAssert.AreEqual(new[] { 10, 50, 100, 250, 500, 1000 }, viewModel.MaxLines.ToArray());
        Assert.AreEqual(10, viewModel.SelectedFontSize);
        viewModel.SelectedFontSize = 14;
        Assert.AreEqual(14, viewModel.SelectedFontSize);

        viewModel.ClearCommand.Execute(null);

        Assert.AreEqual(0, viewModel.Log.NotificationLines.Count);
    }

    [TestMethod]
    public void LogConsoleViewModel_ClearCommandHandlesMissingLog()
    {
        var viewModel = new LogConsoleWindowViewModel { Log = null };

        viewModel.ClearCommand.Execute(null);

        Assert.IsNull(viewModel.Log);
    }

    [TestMethod]
    public void MainWindowViewModel_InitializesAndNotifiesSelectionAndPanelState()
    {
        var queue = new SnackbarMessageQueue();
        var viewModel = new MainWindowViewModel(queue);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var item = new NavItem("Home", typeof(ContentControl), "home");

        Assert.AreSame(queue, viewModel.SnackbarMessageQueue);
        Assert.AreEqual(0, viewModel.MenuItems.Count);
        Assert.IsNull(viewModel.SelectedItem);
        Assert.IsFalse(viewModel.ShowPlanFooter);
        viewModel.MenuItems.Add(item);
        viewModel.SelectedItem = item;
        viewModel.SelectedIndex = 1;
        viewModel.ShowPlanFooter = true;
        viewModel.HideTopPanel = true;

        Assert.AreSame(item, viewModel.SelectedItem);
        Assert.AreEqual(1, viewModel.SelectedIndex);
        Assert.IsTrue(viewModel.ShowPlanFooter);
        Assert.IsFalse(viewModel.IsDarkMode);
        Assert.IsTrue(viewModel.HideTopPanel);
        CollectionAssert.AreEqual(new[] { "SelectedItem", "SelectedIndex", "ShowPlanFooter", "HideTopPanel" }, changed);
        Assert.IsTrue(viewModel.LogConsoleCommand.CanExecute(null));
        Assert.IsTrue(viewModel.OpenAboutCommand.CanExecute(null));
        Assert.IsTrue(viewModel.ChangeLanguageCommand.CanExecute("fr-FR"));
    }

    [TestMethod]
    public void AboutWindowViewModel_InitializesApplicationAndLibraryInformation()
    {
        var viewModel = new AboutWindowViewModel();

        Assert.IsTrue(viewModel.ShowSourceCodeLicense);
        Assert.IsNotNull(viewModel.Settings);
        Assert.IsNotNull(viewModel.AutoUpdate);
        Assert.IsNotNull(viewModel.Libraries);
        Assert.AreEqual(7, viewModel.Libraries.Count);
        Assert.AreEqual("WpfApp", viewModel.Libraries[^1].Name);
        Assert.AreEqual("LGPL", viewModel.Libraries[^1].License);
        viewModel.SoftwareName = "Application";
        viewModel.SoftwareVersion = "1.2.3";
        viewModel.IsActivePlan = true;
        viewModel.ExpirationDate = new DateTime(2030, 1, 1);
        viewModel.ShowSourceCodeLicense = false;
        Assert.AreEqual("Application", viewModel.SoftwareName);
        Assert.AreEqual("1.2.3", viewModel.SoftwareVersion);
        Assert.IsTrue(viewModel.IsActivePlan);
        Assert.AreEqual(new DateTime(2030, 1, 1), viewModel.ExpirationDate);
        Assert.IsFalse(viewModel.ShowSourceCodeLicense);

        var library = new AboutWindowViewModel.Library("Name", "MIT");
        Assert.AreEqual("Name", library.Name);
        Assert.AreEqual("MIT", library.License);
        Assert.IsNull(library.Description);
        Assert.IsNull(library.Url);
    }

    [TestMethod]
    public void PlanRegistrationViewModel_RecalculatesOfflineUrlWhenKeyChanges()
    {
        var viewModel = new PlanRegistrationWindowViewModel();
        var initialUrl = viewModel.OfflineRegistrationUrl;

        viewModel.Key = "updated-license-key";
        viewModel.Email = "user@example.test";
        viewModel.Code = "offline-code";
        viewModel.LastError = "registration failed";

        Assert.AreNotEqual(initialUrl, viewModel.OfflineRegistrationUrl);
        Assert.IsNotNull(viewModel.UUID);
        Assert.AreEqual("updated-license-key", viewModel.Key);
        Assert.AreEqual("user@example.test", viewModel.Email);
        Assert.AreEqual("offline-code", viewModel.Code);
        Assert.AreEqual("registration failed", viewModel.LastError);
    }

    [TestMethod]
    public void SnackbarHelper_HandlesErrorsAndNullQueues()
    {
        RunOnSta(() =>
        {
            SnackbarHelper.EnqueueError(null, new InvalidOperationException("network error"));
            SnackbarHelper.EnqueueError(null, (Exception?)null, null);
            SnackbarHelper.EnqueueError(null, "explicit error");
            SnackbarHelper.EnqueueMessage(null, PackIconKind.Warning, "warning", 0);
            SnackbarHelper.EnqueueMessage(null, "notice", -1);

            var queue = new SnackbarMessageQueue();
            SnackbarHelper.EnqueueError(queue, new InvalidOperationException("queued error"), 2);
            SnackbarHelper.EnqueueMessage(queue, "queued notice", 0);
            Assert.IsNotNull(queue);
        });
    }

    [TestMethod]
    public void WpfWindows_InitializeWithTheirViewModels()
    {
        RunOnSta(() =>
        {
            var application = new Application();
            application.Resources["MaterialDesign.Brush.Secondary"] = System.Windows.Media.Brushes.Pink;
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MaterialDesignThemes.Wpf;component/Themes/MaterialDesign2.Defaults.xaml")
            });

            var logWindow = new LogConsoleWindow();
            Assert.IsInstanceOfType<LogConsoleWindowViewModel>(logWindow.DataContext);

            var logTextBox = (TextBox)typeof(LogConsoleWindow)
                .GetField("tbxLogOutput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(logWindow)!;
            typeof(LogConsoleWindow).GetMethod("TbxLogOutput_TextChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(logWindow, new object[] { logTextBox, new TextChangedEventArgs(TextBox.TextChangedEvent, UndoAction.None) });

            var aboutWindow = new AboutWindow();
            Assert.IsInstanceOfType<AboutWindowViewModel>(aboutWindow.DataContext);
            aboutWindow.DataContext = null;
            InvokeWindowHandler(aboutWindow, "BtnRegister_Click");
            InvokeWindowHandler(aboutWindow, "BtnDownloadUpdate_Click");
            InvokeWindowHandler(aboutWindow, "BtnCheckUpdate_Click");
            InvokeWindowHandler(aboutWindow, "Window_Loaded");
            InvokeWindowHandler(aboutWindow, "BtnSubscribe_Click");

            var registrationWindow = new PlanRegistrationWindow();
            Assert.IsInstanceOfType<PlanRegistrationWindowViewModel>(registrationWindow.DataContext);
            registrationWindow.DataContext = null;
            InvokeWindowHandler(registrationWindow, "btnRegisterOffline_Click");
            InvokeWindowHandler(registrationWindow, "btnRegisterOnline_Click");
            InvokeWindowHandler(registrationWindow, "OpenUrl_Click");
            InvokeWindowHandler(registrationWindow, "CopyUrl_Click");

            var mainWindow = new MainWindow();
            Assert.IsInstanceOfType<MainWindowViewModel>(mainWindow.DataContext);
            mainWindow.DataContext = null;
            InvokeWindowHandler(mainWindow, "Window_Loaded");
            InvokeWindowHandler(mainWindow, "BtnSubscribe_Click");
            var mouseEvent = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left);
            mainWindow.GetType().GetMethod("UIElement_OnPreviewMouseLeftButtonUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(mainWindow, new object[] { mainWindow, mouseEvent });
            var selectionChanged = new DependencyPropertyChangedEventArgs(FrameworkElement.DataContextProperty, null, null);
            mainWindow.GetType().GetMethod("OnSelectedMenuItemChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(mainWindow, new object[] { mainWindow, selectionChanged });
        });
    }

    [TestMethod]
    public void UserElevationHelper_SkipsElevationForUserSettings()
    {
        var settings = new UserAppSettings();

        Assert.IsFalse(settings.MayRequireElevation());
        Assert.IsTrue(settings.EnsureElevation());
    }

    [TestMethod]
    public void LeosacWindowsAppInfo_ProvidesDefaultLogoAndOptionalSettingsCommand()
    {
        var appInfo = new TestWinAppInfo();

        Assert.AreEqual("/WpfApp;component/images/leosac.png", appInfo.ApplicationLogo);
        Assert.IsNull(appInfo.SettingsCommand);
        appInfo.OnAppLoaded();
        appInfo.InitializeMainWindow(new MainWindowViewModel(new SnackbarMessageQueue()));
        appInfo.InitializeAboutWindow(new AboutWindowViewModel());
    }

    [TestMethod]
    public void SnackbarHelper_ReraisesUnconsumedMouseWheelEventsToParent()
    {
        RunOnSta(() =>
        {
            var parent = new ContentControl { Content = new Button() };
            var eventWasReraised = false;
            parent.AddHandler(UIElement.MouseWheelEvent, new RoutedEventHandler((_, _) => eventWasReraised = true));
            var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120)
            {
                RoutedEvent = UIElement.PreviewMouseWheelEvent
            };

            SnackbarHelper.HandlePreviewMouseWheel((Control)parent.Content, args);

            Assert.IsTrue(args.Handled);
            Assert.IsTrue(eventWasReraised);
            var alreadyHandled = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Handled = true
            };
            SnackbarHelper.HandlePreviewMouseWheel(parent, alreadyHandled);
            Assert.IsTrue(alreadyHandled.Handled);
        });
    }

    [TestMethod]
    public void UserAppSettings_NotifiesChangesToUserPreferences()
    {
        var settings = new UserAppSettings();
        var changed = new List<string?>();
        settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settings.UseDarkTheme = true;
        settings.Language = "fr-FR";
        settings.HideTopPanel = true;
        settings.UseDarkTheme = true;

        Assert.IsTrue(settings.IsUserConfiguration);
        Assert.IsTrue(settings.UseDarkTheme);
        Assert.AreEqual("fr-FR", settings.Language);
        Assert.IsTrue(settings.HideTopPanel);
        CollectionAssert.AreEqual(new[] { "UseDarkTheme", "Language", "HideTopPanel" }, changed);
    }

    [TestMethod]
    public void StickyHeaderSupportBase_DefaultsToNoStickyHeader()
    {
        var viewModel = new StickyHeaderViewModel();

        Assert.IsFalse(viewModel.SupportsStickyHeader);
        Assert.IsFalse(viewModel.IsStickyHeaderVisible);
    }

    [TestMethod]
    public void LanguageHelper_ChangesThreadCultures()
    {
        var originalCulture = Thread.CurrentThread.CurrentCulture;
        var originalUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            LangHelper.ChangeLanguage("fr-FR");

            Assert.AreEqual("fr-FR", Thread.CurrentThread.CurrentCulture.Name);
            Assert.AreEqual("fr-FR", Thread.CurrentThread.CurrentUICulture.Name);
            var threwForInvalidCulture = false;
            try
            {
                LangHelper.ChangeLanguage("not_a_culture");
            }
            catch (CultureNotFoundException)
            {
                threwForInvalidCulture = true;
            }
            Assert.IsTrue(threwForInvalidCulture);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
            Thread.CurrentThread.CurrentUICulture = originalUiCulture;
        }
    }

    [TestMethod]
    public void NumericUpDownControl_ClampsTextAndHonorsStepBoundaries()
    {
        RunOnSta(() =>
        {
            var control = new NumericUpDownControl { MinValue = 2, MaxValue = 5, CurrentValue = 3 };
            var textBox = (TextBox)typeof(NumericUpDownControl)
                .GetField("NUDTextBox", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(control)!;
            var up = typeof(NumericUpDownControl).GetMethod("NUDButtonUP_Click", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var down = typeof(NumericUpDownControl).GetMethod("NUDButtonDown_Click", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

            textBox.Text = "99";
            Assert.AreEqual(5u, control.CurrentValue);
            textBox.Text = "not a number";
            Assert.AreEqual(2u, control.CurrentValue);
            textBox.Text = string.Empty;
            up.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(3u, control.CurrentValue);
            up.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(4u, control.CurrentValue);
            up.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(5u, control.CurrentValue);
            up.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(5u, control.CurrentValue);
            down.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(4u, control.CurrentValue);
            down.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(3u, control.CurrentValue);
            down.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(2u, control.CurrentValue);
            down.Invoke(control, new object[] { control, new RoutedEventArgs() });
            Assert.AreEqual(2u, control.CurrentValue);
        });
    }

    [TestMethod]
    public void NumericUpDownControl_HandlesArrowKeyPressAndRelease()
    {
        RunOnSta(() =>
        {
            var control = new NumericUpDownControl { MinValue = 1, MaxValue = 5, CurrentValue = 2 };
            var keyDown = typeof(NumericUpDownControl).GetMethod("NUDTextBox_PreviewKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var keyUp = typeof(NumericUpDownControl).GetMethod("NUDTextBox_PreviewKeyUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            using var source = new HwndSource(new HwndSourceParameters("TestInputSource"));

            keyDown.Invoke(control, new object[] { control, new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Up) });
            Assert.AreEqual(3u, control.CurrentValue);
            keyUp.Invoke(control, new object[] { control, new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Up) });
            keyDown.Invoke(control, new object[] { control, new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Down) });
            Assert.AreEqual(2u, control.CurrentValue);
            keyUp.Invoke(control, new object[] { control, new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Down) });
        });
    }

    private static void InvokeWindowHandler(Window window, string name)
    {
        window.GetType().GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(window, new object[] { window, new RoutedEventArgs() });
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    private sealed class StickyHeaderViewModel : StickyHeaderSupportBase
    {
    }

    private sealed class TestWinAppInfo : LeosacWinAppInfo
    {
        public override void InitializeMainWindow(MainWindowViewModel model)
        {
        }

        public override void InitializeAboutWindow(AboutWindowViewModel model)
        {
        }
    }

    private sealed class TestCommand(bool canExecute) : ICommand
    {
        public bool CanExecuteResult { get; set; } = canExecute;
        public object? LastParameter { get; private set; }
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => CanExecuteResult;

        public void Execute(object? parameter) => LastParameter = parameter;

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class TestNotifyAppender : NotifyAppender
    {
        public void AppendMessage(string message)
        {
            AppendEvent(message, null);
        }

        public void AppendException(string message, Exception exception)
        {
            AppendEvent(message, exception);
        }

        private void AppendEvent(string message, Exception? exception)
        {
            var loggingEvent = new LoggingEvent(
                typeof(BehaviorTests),
                LogManager.GetRepository(),
                "WpfApp.Tests",
                Level.Info,
                message,
                exception);
            DoAppend(loggingEvent);
        }
    }
}
