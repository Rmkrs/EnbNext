namespace EnbNext.Engine;

/// <summary>The renderer's frame measurements, one per renderer, written in place once per measured second.</summary>
internal sealed class LivePerformanceSnapshot
{
    public double Fps {get;private set;}
    public double CpuAverage {get;private set;}
    public double CpuWorst {get;private set;}
    public double P95 {get;private set;}
    public double Maximum {get;private set;}
    public double Gap {get;private set;}
    public double AllocationKiB {get;private set;}
    public int Gen0 {get;private set;}
    public int Resources {get;private set;}
    /// <summary>The seven mean stage times; read only when <see cref="HasStages"/>.</summary>
    public double[] Stages {get;}=new double[7];
    public bool HasStages {get;private set;}
    public string StageScene {get;private set;}="";
    internal void Write(double fps,double cpuAverage,double cpuWorst,double p95,double maximum,double gap,double allocationKiB,
        int gen0,int resources,ReadOnlySpan<double> stageTotals,int stageFrames,string stageScene)
    {
        Fps=fps;CpuAverage=cpuAverage;CpuWorst=cpuWorst;P95=p95;Maximum=maximum;Gap=gap;AllocationKiB=allocationKiB;
        Gen0=gen0;Resources=resources;StageScene=stageScene;
        HasStages=stageFrames!=0;
        for(int i=0;i<Stages.Length;i++)Stages[i]=HasStages&&i<stageTotals.Length?stageTotals[i]/stageFrames:0;
    }
}
