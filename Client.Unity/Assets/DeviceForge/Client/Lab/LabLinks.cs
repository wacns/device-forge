using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Core;

namespace DeviceForge.Client.Lab
{
    /// <summary>
    /// Where the Lab and its news send the player: the sheets and screens of others, in one place. When a sheet is not in
    /// this build its screen opens instead, so a tap is never lost.
    /// </summary>
    public static class LabLinks
    {
        /// <summary>A person was tapped: their talent choice or the rest question while one waits, else their card.</summary>
        public static void Person(Shell shell, int id)
        {
            var g = Session.G;
            if (g == null) return;
            var asks = g.RestQuestion;
            if (g.TalentChoices(id).Length > 0) Talent(shell, id);
            else if (asks != null && asks.Id == id && Flows.OpenRest != null) Rest(shell);
            else Card(shell, id);
        }

        public static void Card(Shell shell, int id)
        {
            if (Flows.OpenPerson == null) { Team(shell); return; }
            Flows.OpenPerson(shell, id);
        }


        public static void Talent(Shell shell, int id) { if (Flows.OpenTalent != null) Flows.OpenTalent(shell, id); else Team(shell); }
        public static void Rest(Shell shell)
        {
            if (Flows.OpenRest == null) { Team(shell); return; }
            Intro.Show("i_rest");
            Flows.OpenRest(shell);
        }


        /// <summary>The people at the door. In the lesson its own step opens it: a stray tap must not bring the first hire forward.</summary>
        public static void Door(Shell shell) { if (Lesson.Active) return; if (Flows.OpenDoor != null) Flows.OpenDoor(shell); else Team(shell); }
        public static void Building(Shell shell) { CompanyScreen.Focus(shell, 2); }
        public static void Team(Shell shell) { CompanyScreen.Focus(shell, 0); }
        public static void Line(Shell shell, LineId line) { if (Flows.OpenLine != null) Flows.OpenLine(shell, line); else shell.Show(ScreenId.Research); }
        public static void Extras(Shell shell) { if (Flows.OpenExtras != null) Flows.OpenExtras(shell); else shell.Show(ScreenId.Research); }
    }
}
