namespace EnbNext.Engine;

/// <summary>One tracked mission as the tracker shows it.</summary>
public readonly record struct EnbMissionTrackerEntry(int Id, string Name, string Step, string Timer);
