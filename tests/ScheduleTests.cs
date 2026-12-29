using System;
using System.IO;
using System.Reflection;

internal static class Program
{
    private static int _failures;
    private static Type _schedule;
    private static Type _form;

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                Console.Error.WriteLine("Usage: ScheduleTests.exe <WorkHourglass.exe>");
                return 2;
            }

            Assembly app = Assembly.Load(File.ReadAllBytes(args[0]));
            _schedule = app.GetType("WorkHourglass.Schedule", true);
            _form = app.GetType("WorkHourglass.HourglassForm", true);

            TestTotalWork();
            TestWeekend();
            TestHolidaysAndMakeup();
            TestElapsed();
            TestWeekly();
            TestMonthly();
            TestWorkdayCount();
            TestFormatHours();
            TestPercent();

            if (_failures > 0)
            {
                Console.Error.WriteLine(_failures + " test(s) failed.");
                return 1;
            }

            Console.WriteLine("All schedule tests passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static void TestTotalWork()
    {
        object value = _schedule.GetProperty(
            "TotalWorkSeconds",
            BindingFlags.Public | BindingFlags.Static).GetValue(null, null);
        Near("total work seconds", (double)value, 8.0 * 3600.0);
    }

    private static void TestWeekend()
    {
        Check("Friday is weekday", !(bool)InvokeSchedule("IsWeekend", new DateTime(2026, 12, 25)));
        Check("Saturday is weekend", (bool)InvokeSchedule("IsWeekend", new DateTime(2026, 12, 26)));
        Check("Sunday is weekend", (bool)InvokeSchedule("IsWeekend", new DateTime(2026, 12, 27)));
        Check("Monday is weekday", !(bool)InvokeSchedule("IsWeekend", new DateTime(2026, 12, 28)));
    }

    private static void TestHolidaysAndMakeup()
    {
        Check("2026-01-01 holiday", (bool)InvokeSchedule("IsHoliday", new DateTime(2026, 1, 1)));
        Check("2026-01-02 holiday", (bool)InvokeSchedule("IsHoliday", new DateTime(2026, 1, 2)));
        Check("2026-01-01 not workday", !(bool)InvokeSchedule("IsWorkday", new DateTime(2026, 1, 1)));
        Check("2026-01-04 Sunday makeup", (bool)InvokeSchedule("IsMakeupWorkday", new DateTime(2026, 1, 4)));
        Check("2026-01-04 workday", (bool)InvokeSchedule("IsWorkday", new DateTime(2026, 1, 4)));
        Check("2026-02-14 Saturday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2026, 2, 14)));
        Check("2026-02-15 holiday", !(bool)InvokeSchedule("IsWorkday", new DateTime(2026, 2, 15)));
        Check("2026-05-09 Saturday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2026, 5, 9)));
        Check("2026-10-10 Saturday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2026, 10, 10)));

        Check("2027-01-01 holiday", !(bool)InvokeSchedule("IsWorkday", new DateTime(2027, 1, 1)));
        Check("2027-01-31 Sunday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 1, 31)));
        Check("2027-02-05 holiday", !(bool)InvokeSchedule("IsWorkday", new DateTime(2027, 2, 5)));
        Check("2027-02-13 holiday", !(bool)InvokeSchedule("IsWorkday", new DateTime(2027, 2, 13)));
        Check("2027-02-14 Sunday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 2, 14)));
        Check("2027-02-15 workday", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 2, 15)));
        Check("2027-05-08 Saturday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 5, 8)));
        Check("2027-09-26 Sunday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 9, 26)));
        Check("2027-10-09 Saturday makeup", (bool)InvokeSchedule("IsWorkday", new DateTime(2027, 10, 9)));
    }

    private static void TestElapsed()
    {
        Near("09:00 before work", Elapsed(new DateTime(2026, 12, 24, 9, 0, 0)), 0.0);
        Near("10:00 start", Elapsed(new DateTime(2026, 12, 24, 10, 0, 0)), 0.0);
        Near("10:30", Elapsed(new DateTime(2026, 12, 24, 10, 30, 0)), 1800.0);
        Near("12:00 lunch start", Elapsed(new DateTime(2026, 12, 24, 12, 0, 0)), 7200.0);
        Near("12:30 lunch paused", Elapsed(new DateTime(2026, 12, 24, 12, 30, 0)), 7200.0);
        Near("13:00 lunch end", Elapsed(new DateTime(2026, 12, 24, 13, 0, 0)), 7200.0);
        Near("13:30", Elapsed(new DateTime(2026, 12, 24, 13, 30, 0)), 9000.0);
        Near("19:00 work end", Elapsed(new DateTime(2026, 12, 24, 19, 0, 0)), 28800.0);
        Near("20:00 after work", Elapsed(new DateTime(2026, 12, 24, 20, 0, 0)), 28800.0);
    }

    private static void TestWeekly()
    {
        Near("Thursday 16:07 weekly", Weekly(new DateTime(2026, 12, 24, 16, 7, 0)), 29.0 * 3600.0 + 7.0 * 60.0);
        Near("Friday 19:00 weekly", Weekly(new DateTime(2026, 12, 25, 19, 0, 0)), 40.0 * 3600.0);
        Near("Saturday weekly", Weekly(new DateTime(2026, 12, 26, 12, 0, 0)), 40.0 * 3600.0);
        Near("Sunday weekly", Weekly(new DateTime(2026, 12, 27, 12, 0, 0)), 40.0 * 3600.0);
        Near("Monday 10:30 weekly", Weekly(new DateTime(2026, 12, 28, 10, 30, 0)), 1800.0);
        Near("Monday 10:00 weekly", Weekly(new DateTime(2026, 12, 28, 10, 0, 0)), 0.0);
        Near("New Year week total", WeeklyTotal(new DateTime(2026, 12, 29, 10, 30, 0)), 32.0 * 3600.0);
        Near("New Year week elapsed", Weekly(new DateTime(2026, 12, 29, 10, 30, 0)), 8.5 * 3600.0);
        Near("Spring makeup week total", WeeklyTotal(new DateTime(2027, 1, 26, 10, 30, 0)), 48.0 * 3600.0);
        Near("Spring makeup week elapsed", Weekly(new DateTime(2027, 1, 26, 10, 30, 0)), 8.5 * 3600.0);
        Near("Spring Festival week total", WeeklyTotal(new DateTime(2027, 2, 9, 10, 0, 0)), 8.0 * 3600.0);
        Near("Spring Festival holiday day", Weekly(new DateTime(2027, 2, 9, 10, 0, 0)), 0.0);
        Near("Spring makeup Sunday elapsed", Weekly(new DateTime(2027, 2, 14, 19, 0, 0)), 8.0 * 3600.0);
    }

    private static void TestMonthly()
    {
        Near("Thursday 16:07 monthly", Monthly(new DateTime(2026, 12, 24, 16, 7, 0)), 141.0 * 3600.0 + 7.0 * 60.0);
        Near("Friday 19:00 monthly", Monthly(new DateTime(2026, 12, 25, 19, 0, 0)), 152.0 * 3600.0);
        Near("Saturday monthly", Monthly(new DateTime(2026, 12, 26, 12, 0, 0)), 152.0 * 3600.0);
        Near("Monday 10:30 monthly", Monthly(new DateTime(2026, 12, 28, 10, 30, 0)), 152.5 * 3600.0);
        Near("Month end 19:00 monthly", Monthly(new DateTime(2026, 12, 31, 19, 0, 0)), 184.0 * 3600.0);
        Near("January 1 monthly", Monthly(new DateTime(2026, 1, 1, 10, 0, 0)), 0.0);
        Near("2027 Spring Festival holiday monthly", Monthly(new DateTime(2027, 2, 9, 10, 0, 0)), 32.0 * 3600.0);
        Near("2027 Spring makeup Sunday 10:00 monthly", Monthly(new DateTime(2027, 2, 14, 10, 0, 0)), 32.0 * 3600.0);
        Near("2027 Spring makeup Sunday 19:00 monthly", Monthly(new DateTime(2027, 2, 14, 19, 0, 0)), 40.0 * 3600.0);
        Near("2027 month end monthly", Monthly(new DateTime(2027, 1, 31, 19, 0, 0)), 168.0 * 3600.0);
    }

    private static void TestWorkdayCount()
    {
        Check("December 2026 workdays", Workdays(new DateTime(2026, 12, 24)) == 23);
        Check("January 2026 workdays", Workdays(new DateTime(2026, 1, 1)) == 21);
        Check("February 2026 workdays", Workdays(new DateTime(2026, 2, 1)) == 16);
        Check("January 2027 workdays", Workdays(new DateTime(2027, 1, 1)) == 21);
        Check("February 2027 workdays", Workdays(new DateTime(2027, 2, 1)) == 15);
    }

    private static void TestFormatHours()
    {
        Equal("format 29h7m", Format(29.0 * 3600.0 + 7.0 * 60.0), "29.1");
        Equal("format 8h", Format(8.0 * 3600.0), "8");
        Equal("format 0", Format(0.0), "0");
        Equal("format 152.5h", Format(152.5 * 3600.0), "152.5");
        Equal("format 141h7m", Format(141.0 * 3600.0 + 7.0 * 60.0), "141.1");
    }

    private static void TestPercent()
    {
        Equal("percent 29h7m of 40h", Percent(29.0 * 3600.0 + 7.0 * 60.0, 40.0 * 3600.0), "72%");
        Equal("percent full", Percent(40.0 * 3600.0, 40.0 * 3600.0), "100%");
        Equal("percent zero", Percent(0.0, 40.0 * 3600.0), "0%");
        Equal("percent 152.5 of 184", Percent(152.5 * 3600.0, 184.0 * 3600.0), "82%");
    }

    private static object InvokeSchedule(string name, params object[] args)
    {
        MethodInfo method = _schedule.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
        if (method == null)
        {
            throw new Exception("Schedule method not found: " + name);
        }
        return method.Invoke(null, args);
    }

    private static object InvokeForm(string name, params object[] args)
    {
        MethodInfo method = _form.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
        if (method == null)
        {
            throw new Exception("HourglassForm method not found: " + name);
        }
        return method.Invoke(null, args);
    }

    private static double Elapsed(DateTime time)
    {
        return (double)InvokeForm("ElapsedWorkSeconds", time);
    }

    private static double Weekly(DateTime time)
    {
        return (double)InvokeForm("WeeklyWorkSeconds", time);
    }

    private static double WeeklyTotal(DateTime time)
    {
        return (double)InvokeForm("WeeklyTotalWorkSeconds", time);
    }

    private static double Monthly(DateTime time)
    {
        return (double)InvokeForm("MonthlyWorkSeconds", time);
    }

    private static int Workdays(DateTime time)
    {
        return (int)InvokeForm("WorkdaysInMonth", time);
    }

    private static string Format(double seconds)
    {
        return (string)InvokeForm("FormatHours", seconds);
    }

    private static string Percent(double seconds, double totalSeconds)
    {
        return (string)InvokeForm("WeeklyPercentText", seconds, totalSeconds);
    }

    private static void Check(string name, bool condition)
    {
        if (condition)
        {
            Console.WriteLine("PASS " + name);
            return;
        }
        _failures++;
        Console.Error.WriteLine("FAIL " + name);
    }

    private static void Equal(string name, string actual, string expected)
    {
        if (string.Equals(actual, expected, StringComparison.Ordinal))
        {
            Console.WriteLine("PASS " + name + " = " + actual);
            return;
        }
        _failures++;
        Console.Error.WriteLine("FAIL " + name + ": expected '" + expected + "', got '" + actual + "'");
    }

    private static void Near(string name, double actual, double expected)
    {
        if (Math.Abs(actual - expected) < 0.001)
        {
            Console.WriteLine("PASS " + name + " = " + actual.ToString("0.###"));
            return;
        }
        _failures++;
        Console.Error.WriteLine("FAIL " + name + ": expected " + expected + ", got " + actual);
    }
}
