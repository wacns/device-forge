using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // The people of the company and the research points they earn (docs/DEPTH.md 1 and 2).
    // Saved with the game: public fields and lists only. Saved numbers are appended, never renumbered.

    public enum Skill { Circuit = 0, Craft = 1, Code = 2 }

    public enum Job { Ideas = 0, Breakthrough = 1, Phone = 2, Rest = 3, Course = 4 }

    /// <summary>Where research points came from.</summary>
    public enum RpSource { Desk = 0, Spark = 1, Launch = 2, Card = 3, Refund = 4 }

    [Serializable]
    public sealed class Person
    {
        public int Id;                                  // 0 = the founder; unique, never reused
        public int Cast = -1;                           // row of Defs.Cast; -1: founder or imported from an old save
        public string Name = "", Face = "";             // Face is a picture key: "people/dev_07"
        public int[] Skill = new int[3];                // 1..10, indexed by Skill
        public double[] Practice = new double[3];       // weeks of use towards the next point
        public double Energy = 100;                     // 0..100
        public int Talent = -1, Talent2 = -1;           // index into Defs.Talents
        public bool Here;                               // on the team
        public int Job;                                 // Job
        public int Target = -1;                         // project id or product id
        public int Until = -1;                          // first week after a rest or course
        public int CourseSkill = -1, LastCourseYear;
        public bool AutoRest = true;
        public int HiredWeek = -1;
        public int Badge = -1;                          // 0 Chief, 1 Supply (the old lead seats)
        public double PayFactor = 1;                    // 1.2 after a matched job offer
        public double IdeasMade;
        public int PhonesMade, Breakthroughs, BestProductId = -1;
        public int IdeasWeeks;                          // weeks spent on Ideas, for the Spark
        public bool PushOn;                             // asked to push on once: rests at 10 instead of 30
        public int Back = -1;                           // breakthrough that waits for this person to come back
        public int AwayWeek = -1;                       // outside: the week since when the waiting years count
        public int LeftWeek = -1;                       // when they last left the company, -1 never
        public int Frugal = -1;                         // LineId a Frugal makes cheaper; -1 not frugal
    }

    [Serializable]
    public sealed class PeopleState
    {
        public List<Person> All = new List<Person>();   // the founder first; people who left or wait outside stay in the list
        public List<int> Door = new List<int>();        // person ids knocking now
        public int NextDoor = 13;
        public double Rp, RpEarned, RpSpent;
        public string Pin = "";                         // key of the pinned goal, "" = the cheapest
        public bool RestAsked;                          // the first rest question has its answer
        public int AskedWeek = -1;                      // week it was asked, -1 not yet
        public List<int> LastDoor = new List<int>();    // who knocked last time
    }
}
