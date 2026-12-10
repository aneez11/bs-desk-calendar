using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TaskbarNepaliCalendar.Services;

namespace TaskbarNepaliCalendar.UI
{
    /// <summary>
    /// Interaction logic for CalendarWindow.xaml
    /// </summary>
    public partial class CalendarWindow : Window
    {
        public CalendarWindow()
        {
            InitializeComponent();

            // Position the window on the taskbar
            PositionOnTaskbar();

            // Display today's date
            DisplayTodaysDate();
        }

        private void PositionOnTaskbar()
        {
            var screen = SystemParameters.WorkArea;
            this.Left = screen.Width - this.Width - 10; // 10 pixels from right edge
            this.Top = screen.Height - this.Height - 10; // 10 pixels from bottom edge
        }

        private void DisplayTodaysDate()
        {
            var service = new NepaliCalendarService();
            service.Start();

            var today = DateTime.Today;
            var tooltip = service.GetCurrentTooltip();

            englishDateText.Text = today.ToString("dddd, MMMM dd, yyyy");
            nepaliDateText.Text = "Nepali: " + tooltip.Split('\n')[0]; // Assuming tooltip has Nepali date first
            dayText.Text = today.ToString("dddd");
        }
    }
}