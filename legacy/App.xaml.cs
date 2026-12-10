using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using TaskbarNepaliCalendar.Services;

namespace TaskbarNepaliCalendar
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        private NepaliCalendarService? _calendarService;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Start the calendar service
            _calendarService = new NepaliCalendarService();
            _calendarService.Start();

            // Show the calendar window
            var calendarWindow = new UI.CalendarWindow();
            calendarWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
        }
    }
}