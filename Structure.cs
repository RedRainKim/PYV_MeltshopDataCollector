namespace PYVS_MeltshopDataCollector
{
    partial class Program
    {
        //meltshop operation data
        public struct MeltshopData
        {
            public string heat;            //heat number   
            public string porder;          //pre-order number
            public short strand;           //strand number (not use)
            public short seq;              //sequence number (default = 1)

            public int eafEE_pre;          //EAF Preparation step electric energy
            public int eafEE_melt1;        //EAF Melting 1 step electric energy
            public int eafEE_melt2;        //EAF Melting 2 step electric energy
            public int eafEE_melt3;        //EAF Melting 3 step electric energy
            public int eafEE_meltExtra;    //EAF Melting Extra step electric energy
            public int eafEE_ref;          //EAF Refining step electric energy

            public int eafModuleFuel_pre;      //EAF Preparation step total module fuel(NG)
            public int eafModuleFuel_melt1;    //EAF Melting 1 step total module fuel(NG)
            public int eafModuleFuel_melt2;    //EAF Melting 2 step total module fuel(NG)
            public int eafModuleFuel_melt3;    //EAF Melting 3 step total module fuel(NG)
            public int eafModuleFuel_meltExtra;//EAF Melting Extra steptotal module fuel(NG)
            public int eafModuleFuel_ref;      //EAF Refining step total module fuel(NG)

            public int eafLadleWaitTime;    //EAF Ladle wait time(sec)
            public int eafTiltBackTon;      //EAF Hot heel weight (Titling back ton)


            public string EAF_SAMPLE_TIME1;
            public double EAF_SAMPLE_TEMP1;
            public double EAF_SAMPLE_OXYGEN1;
            public double EAF_SAMPLE_CARBON1;
            public double EAF_SAMPLE_ENERGY1;
            public string EAF_SAMPLE_TIME2;
            public double EAF_SAMPLE_TEMP2;
            public double EAF_SAMPLE_OXYGEN2;
            public double EAF_SAMPLE_CARBON2;
            public double EAF_SAMPLE_ENERGY2;   
            public string EAF_SAMPLE_TIME3;
            public double EAF_SAMPLE_TEMP3;
            public double EAF_SAMPLE_OXYGEN3;
            public double EAF_SAMPLE_CARBON3;
            public double EAF_SAMPLE_ENERGY3;

            public void InitData()
            {
                this.heat = null;
                this.porder = null;
                this.strand = 0;
                this.seq = 0;
                this.eafEE_pre = 0;
                this.eafEE_melt1 = 0;
                this.eafEE_melt2 = 0;
                this.eafEE_melt3 = 0;
                this.eafEE_meltExtra = 0;
                this.eafEE_ref = 0;
                this.eafModuleFuel_pre = 0;
                this.eafModuleFuel_melt1 = 0;
                this.eafModuleFuel_melt2 = 0;
                this.eafModuleFuel_melt3 = 0;
                this.eafModuleFuel_meltExtra = 0;
                this.eafModuleFuel_ref = 0;
                this.eafLadleWaitTime = 0;
                this.eafTiltBackTon = 0;
                this.EAF_SAMPLE_TIME1 = "              ";
                this.EAF_SAMPLE_TEMP1 = 0;
                this.EAF_SAMPLE_OXYGEN1 = 0;
                this.EAF_SAMPLE_CARBON1 = 0;
                this.EAF_SAMPLE_ENERGY1 = 0;
                this.EAF_SAMPLE_TIME2 = "              ";
                this.EAF_SAMPLE_TEMP2 = 0;
                this.EAF_SAMPLE_OXYGEN2 = 0;
                this.EAF_SAMPLE_CARBON2 = 0;
                this.EAF_SAMPLE_ENERGY2 = 0;
                this.EAF_SAMPLE_TIME3 = "              ";
                this.EAF_SAMPLE_TEMP3 = 0;
                this.EAF_SAMPLE_OXYGEN3 = 0;
                this.EAF_SAMPLE_CARBON3 = 0;
                this.EAF_SAMPLE_ENERGY3 = 0;
            }
        }

        public struct LFData
        {
            public string heat;            //heat number   
            public short seq;              //sequence number (default = 1)

            public short NUM_OF_TREATMENT;  // LF treatment count
            public int REFINING_TIME;       // LF refining time
            public int LF_POWER_ONTIME;     // LF power on time
            public int ENERGY_TOTAL;
            public int STIRRING_PLUG1_AR_TIME;
            public double STIRRING_PLUG1_AR_CON;
            public int STIRRING_PLUG2_AR_TIME;
            public double STIRRING_PLUG2_AR_CON;
            public double START_SLAG_WGT;
            public double FINAL_SLAG_WGT;


            public void InitData()
            {
                this.heat = null;
                this.seq = 0;
                this.NUM_OF_TREATMENT = 0;
                this.REFINING_TIME = 0;
                this.LF_POWER_ONTIME = 0;
                this.ENERGY_TOTAL = 0;
                this.STIRRING_PLUG1_AR_TIME = 0;
                this.STIRRING_PLUG1_AR_CON = 0;
                this.STIRRING_PLUG2_AR_TIME = 0;
                this.STIRRING_PLUG2_AR_CON = 0;
                this.START_SLAG_WGT = 0;
                this.FINAL_SLAG_WGT = 0;
            }

        }

    }
}
