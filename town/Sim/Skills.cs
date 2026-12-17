namespace Town.Sim;

/// <summary>Stage 8.4 fields: practice in the current job, and the job it belongs to.</summary>
public sealed partial class Npc
{
    /// Work ticks in the current job (resets when the job changes).
    public double Practice;
    /// The job the practice belongs to.
    public Job SkillJob;
    /// False until the NPC's first work tick, when its practice is drawn (an experienced start).
    internal bool SkillSeeded;
}

/// <summary>
/// Stage 8.4: skill grows with practice and raises output. Behind Cfg.Skills: with the switch off none of this runs,
/// and the town is the one of stage 8.3. The wage is paid before SkillWork, so skill changes output, not pay.
/// </summary>
public sealed partial class TownSim
{
    /// Practice needed for most of a skill: three 8-hour work days.
    const double SkillTau = 3 * 480;

    Random? _skillRng;   // own stream, created on first use: the first work tick of each NPC draws its experienced start

    /// Called each tick an NPC works at its workplace (Inside, with Cfg.Skills), after the wage and before the output.
    partial void SkillWork(Npc n, ref double workFactor)
    {
        if (!n.SkillSeeded)
        {
            // The town's first workers are not all beginners: a random practice of 0 to 5 Tau.
            n.SkillSeeded = true;
            n.SkillJob = n.Job;
            _skillRng ??= new Random(Cfg.Seed * 104395303 + 43);
            n.Practice = _skillRng.NextDouble() * 5 * SkillTau;
        }
        else if (n.SkillJob != n.Job)
        {
            // A new job starts from scratch.
            n.SkillJob = n.Job;
            n.Practice = 0;
        }

        n.Practice += 1;
        double skill = 1 - Math.Exp(-n.Practice / SkillTau);
        workFactor *= 0.7 + 0.6 * skill;   // a beginner works at 0.7, a master at 1.3
    }

    /// Mean skill (0 to 1) over the living workers (Job != None); 0 when there are none.
    public double MeanSkill()
    {
        double sum = 0;
        int count = 0;
        foreach (var n in People)
        {
            if (!n.Alive || n.Job == Job.None) continue;
            sum += 1 - Math.Exp(-n.Practice / SkillTau);
            count++;
        }
        return count == 0 ? 0 : sum / count;
    }
}
