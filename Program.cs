using System;
using System.Threading;
using System.Data;
using System.Data.SqlClient;
using NLog;
using S7.Net;


namespace PYVS_MeltshopDataCollector
{
    partial class Program
    {
        //define members
        private static readonly int _delay = 600000;    //main delay time (milisecond)

        private static string _conHIS = "Data Source = 172.19.71.211; Initial Catalog = L2HIS; Persist Security Info=True;User ID = MS_L2USER; Password=MS_L2USER;MultipleActiveResultSets=True;Pooling=true;Max Pool Size=10;Connection Lifetime = 120; Connect Timeout = 60";
        private static string _conEXT = "Data Source = 172.19.71.211; Initial Catalog = L2EXCH; Persist Security Info=True;User ID = MS_L2USER; Password=MS_L2USER;MultipleActiveResultSets=True;Pooling=true;Max Pool Size=10;Connection Lifetime = 120; Connect Timeout = 60";
        private static bool dbStatus = false; //database status
        private static int lastheat = 0;
        private static int lastheatLF = 0;

        //PLC
        private static Plc plc;
        private static string ipaddr_EAFPLC = "172.16.11.40";    //EAF PLC address   
        private static short rack = 0; //PLC Rack
        private static short slot = 3; //Slot 
        private static bool plcStatus = false;

        //logging object - NLog package library
        private static Logger _log = LogManager.GetCurrentClassLogger();

        static void Main(string[] args)
        {
            //set console size(width,height)
            try
            {
                Console.SetWindowSize(80, 30);
            }
            catch (Exception e)             
            {
                _log.Error(e.Message);
            }
            

            _log.Info("==================================================");
            _log.Info("PYVS_MeltshopDataCollector Process start...");
            _log.Info("Location : {0}", Environment.CurrentDirectory);
            _log.Info("==================================================");

            try
            {
                //PLC connectivity information
                plc = new Plc(CpuType.S7300, ipaddr_EAFPLC, rack, slot);

                MeltshopData meltshopData = new MeltshopData();
                LFData LFData = new LFData();

                while (true)
                {
                    try
                    {
                        //checking database connection
                        if (!dbStatus) InitializeDataBase();
                        if (!plcStatus || (plc != null && !plc.IsConnected)) InitializePLC();

                        //data initialize
                        meltshopData.InitData();
                        LFData.InitData();

                        ///////////////////////////////////////////////////////////////////////////////////
                        /// EAF result
                        /// //////////////////////////////////////////////////////////////////////////////
                        int reportHeatno = GetLastHeat();

                        //for test - old heat "SELECT TOP 100 REPORT_COUNTER FROM REPORTS WHERE AREA_ID = 400 ORDER BY REPORT_COUNTER DESC"
                        //reportHeatno = 125320;

                        //check report number
                        if (reportHeatno == 0)
                        {
                            _log.Warn("Fail to get EAF heat report : {0}", reportHeatno);
                        }

                        //compare last sent heat number
                        if (reportHeatno > 0 && lastheat != reportHeatno)
                        {
                            _log.Info("Found new EAF heat report : {0}", reportHeatno);

                            //Collect data
                            if (GetMeltshopData(reportHeatno, ref meltshopData))
                            {
                                //data send to MES
                                if (SendMessage(ref meltshopData))
                                {
                                    lastheat = reportHeatno;
                                    _log.Info("Data send complete... {0}/{1}", reportHeatno, meltshopData.heat.ToString());
                                    _log.Info("==================================================");
                                }
                            }
                        }

                        ///////////////////////////////////////////////////////////////////////////////////
                        /// LF result
                        /// //////////////////////////////////////////////////////////////////////////////
                        int reportHeatnoLF = GetLastHeatLF();

                        //check report number
                        if (reportHeatnoLF == 0)
                        {
                            _log.Warn("Fail to get LF heat report : {0}", reportHeatnoLF);
                        }

                        //compare last heat LF
                        if (reportHeatnoLF > 0 && lastheatLF != reportHeatnoLF)
                        {
                            _log.Info("Found new LRF heat report : {0}", reportHeatnoLF);

                            //Collect data
                            if (GetLFData(reportHeatnoLF, ref LFData))
                            {
                                //data send to MES
                                if (SendMessage(ref LFData))
                                {
                                    lastheatLF = reportHeatnoLF;
                                    _log.Info("Data send complete... {0}/{1}", reportHeatnoLF, LFData.heat.ToString());
                                    _log.Info("==================================================");
                                }
                            }

                        }
                    }
                    catch (Exception ex)
                    {
                        _log.Error(ex, "Unexpected error in main loop");
                    }
                    Console.Write(".");
                    Thread.Sleep(_delay);

                }//end while                

            }
            catch (Exception e)
            {
                _log.Error(e.Message);
            }
        }

        private static void InitializeDataBase()
        {
            try
            {
                _log.Warn("Database initialize.....");

                // Connection check...
                using (SqlConnection conn = new SqlConnection(_conHIS))
                {
                    conn.Open();
                    dbStatus = true;
                }
                using (SqlConnection conn = new SqlConnection(_conEXT))
                {
                    conn.Open();
                }
                _log.Info("Database initialize success....");
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex.Message);
            }
        }

        private static void InitializePLC()
        {
            _log.Warn("PLC Connection initialize start.....");

            try
            {
                // Connect PLC
                if (plc == null)
                {
                    plc = new Plc(CpuType.S7300, ipaddr_EAFPLC, rack, slot);
                }

                if (!plc.IsConnected)
                {
                   plc.Open();
                }

                plcStatus = plc.IsConnected;
                if (plcStatus)
                {
                    _log.Info("PLC Connection initialize success....");
                }
                else
                {
                    _log.Error("PLC Connection initialize failed....");
                }
            }
            catch (Exception ex)
            {
                _log.Error(ex, "Unexpected error while initializing PLC");
            }
        }

        private static int GetLastHeat()
        {
            int reportno = 0;

            try
            {
                #region SQL
                //Get last report heat number
                string sql = "SELECT REPORT_COUNTER FROM REPORTS WHERE REPORT_COUNTER = (SELECT TOP 1 REPORT_COUNTER FROM REPORTS WHERE AREA_ID = 400 ORDER BY REPORT_COUNTER DESC)";
                #endregion

                //
                using (SqlConnection con = new SqlConnection(_conHIS))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.HasRows)
                        {
                            reader.Read();
                            reportno = Convert.ToInt32(reader["REPORT_COUNTER"]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex.Message);
            }

            return reportno;
        }

        private static int GetLastHeatLF()
        {
            int reportno = 0;

            try
            {
                #region SQL
                //Get last report heat number
                string sql = "SELECT REPORT_COUNTER FROM REPORTS WHERE REPORT_COUNTER = (SELECT TOP 1 REPORT_COUNTER FROM REPORTS WHERE AREA_ID = 600 ORDER BY REPORT_COUNTER DESC)";
                #endregion

                //
                using (SqlConnection con = new SqlConnection(_conHIS))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.HasRows)
                        {
                            reader.Read();
                            reportno = Convert.ToInt32(reader["REPORT_COUNTER"]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex.Message);
            }

            return reportno;
        }

        private static bool GetMeltshopData(int reportno, ref MeltshopData mdata)
        {
            bool eafOk = false;
            try
            {
                ///////////////////////////////////////////////////////
                /// EAF Event data
                ///////////////////////////////////////////////////////
                #region SQL
                //Get last report heat number
                const string sql = "SELECT HEAT_ID, PO_ID, " +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'PREPARATION'),0) AS PRE_EE," +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING1'),0) AS MELT1_EE," +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING2'),0) AS MELT2_EE," +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING3'),0) AS MELT3_EE," +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING EXTRA'),0) AS MELTEX_EE," +
                    "ISNULL((SELECT ELECTRIC_ENERGY FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'REFINING'),0) AS REF_EE," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'PREPARATION'),0) AS PRE_FUEL," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING1'),0) AS MELT1_FUEL," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING2'),0) AS MELT2_FUEL," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING3'),0) AS MELT3_FUEL," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'MELTING EXTRA'),0) AS MELTEX_FUEL," +
                    "ISNULL((SELECT TOTAL_MODULE_FUEL FROM REP_EAF_STEPS WHERE REPORT_COUNTER = @reportno AND STEP_NAME = 'REFINING'),0) AS REF_FUEL " +
                    "FROM REPORTS WHERE REPORT_COUNTER = @reportno";
                #endregion

                //_log.Debug(sql);

                using (SqlConnection con = new SqlConnection(_conHIS))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.Add("@reportno", SqlDbType.Int).Value = reportno;
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.HasRows)
                        {
                            reader.Read();
                            mdata.heat = reader["HEAT_ID"].ToString().Trim();
                            mdata.porder = reader["PO_ID"].ToString().Trim();

                            mdata.eafEE_pre = Convert.ToInt32(reader["PRE_EE"]);
                            mdata.eafEE_melt1 = Convert.ToInt32(reader["MELT1_EE"]);
                            mdata.eafEE_melt2 = Convert.ToInt32(reader["MELT2_EE"]);
                            mdata.eafEE_melt3 = Convert.ToInt32(reader["MELT3_EE"]);
                            mdata.eafEE_meltExtra = Convert.ToInt32(reader["MELTEX_EE"]);
                            mdata.eafEE_ref = Convert.ToInt32(reader["REF_EE"]);

                            mdata.eafModuleFuel_pre = Convert.ToInt32(reader["PRE_FUEL"]);
                            mdata.eafModuleFuel_melt1 = Convert.ToInt32(reader["MELT1_FUEL"]);
                            mdata.eafModuleFuel_melt2 = Convert.ToInt32(reader["MELT2_FUEL"]);
                            mdata.eafModuleFuel_melt3 = Convert.ToInt32(reader["MELT3_FUEL"]);
                            mdata.eafModuleFuel_meltExtra = Convert.ToInt32(reader["MELTEX_FUEL"]);
                            mdata.eafModuleFuel_ref = Convert.ToInt32(reader["REF_FUEL"]);

                            _log.Info("Data collecting finished ...");
                            eafOk = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex, "GetMeltshopData (EAF Event DB) failed. reportno={0}", reportno);
                return false;
            }
            if (!eafOk)
            {
                return false;
            }

            ///////////////////////////////////////////////////////
            /// Ladle wait time PLC data
            ///////////////////////////////////////////////////////
            try
            {
                if (!plcStatus || plc == null || !plc.IsConnected)
                {
                    InitializePLC();
                }

                if (plcStatus && plc != null && plc.IsConnected)
                {
                    //Ladle wait time (PLC data)
                    mdata.eafLadleWaitTime = ((ushort)plc.Read("DB220.DBW706")).ConvertToShort(); //Ladle wait time (sec) [INT]
                    _log.Info("EAF ladle wait time(sec) : {0}", mdata.eafLadleWaitTime.ToString());

                    //EAF Hot heel weight (Tilting back ton) (PLC data)
                    mdata.eafTiltBackTon = ((ushort)plc.Read("DB220.DBW708")).ConvertToShort(); //Ladle wait time (sec) [INT]
                    _log.Info("EAF Hot Heel weight(ton) : {0}", mdata.eafTiltBackTon);
                    if (mdata.eafTiltBackTon < 0) mdata.eafTiltBackTon = 0; //for prevent error
                }
                else
                {
                    _log.Warn("PLC not connected. Skipping PLC read for reportno={0}", reportno);
                }
            }
            catch (Exception ex)
            {
                plcStatus = false;
                _log.Error(ex, "PLC read failed in GetMeltshopData. reportno={0}", reportno);
            }


            ///////////////////////////////////////////////////////
            /// Sampling data (DB data)
            ///////////////////////////////////////////////////////
            try
            {
                #region SQL_SamplingData
                //Get last report heat number
                const string sqlSampling = "SELECT SAMPLE_DATE, TEMPERATURE_VALUE, OXYGEN_VALUE, CARBON_VALUE, ENERGY FROM REP_SAMPLES WHERE REPORT_COUNTER = @reportno ORDER BY SAMPLE_COUNTER DESC";

                #endregion

                using (SqlConnection con = new SqlConnection(_conHIS))
                using (SqlCommand cmd = new SqlCommand(sqlSampling, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.Add("@reportno", SqlDbType.Int).Value = reportno;
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        short cnt = 1;
                        while (reader.Read() && cnt <= 3)
                        {
                            string sampleTime = reader["SAMPLE_DATE"] == DBNull.Value
                                ? string.Empty
                                : Convert.ToDateTime(reader["SAMPLE_DATE"]).ToString("yyyyMMddHHmmss");
                            double temp = GetDouble(reader, "TEMPERATURE_VALUE");
                            double oxygen = GetDouble(reader, "OXYGEN_VALUE");
                            double carbon = GetDouble(reader, "CARBON_VALUE");
                            double energy = GetDouble(reader, "ENERGY");

                            if (cnt == 1)
                            {
                                mdata.EAF_SAMPLE_TIME1 = sampleTime;
                                mdata.EAF_SAMPLE_TEMP1 = temp;
                                mdata.EAF_SAMPLE_OXYGEN1 = oxygen;
                                mdata.EAF_SAMPLE_CARBON1 = carbon;
                                mdata.EAF_SAMPLE_ENERGY1 = energy;
                            }
                            else if (cnt == 2)
                            {
                                mdata.EAF_SAMPLE_TIME2 = sampleTime;
                                mdata.EAF_SAMPLE_TEMP2 = temp;
                                mdata.EAF_SAMPLE_OXYGEN2 = oxygen;
                                mdata.EAF_SAMPLE_CARBON2 = carbon;
                                mdata.EAF_SAMPLE_ENERGY2 = energy;
                            }
                            else if (cnt == 3)
                            {
                                mdata.EAF_SAMPLE_TIME3 = sampleTime;
                                mdata.EAF_SAMPLE_TEMP3 = temp;
                                mdata.EAF_SAMPLE_OXYGEN3 = oxygen;
                                mdata.EAF_SAMPLE_CARBON3 = carbon;
                                mdata.EAF_SAMPLE_ENERGY3 = energy;
                            }

                            _log.Info("Sampling {0} : {1}/{2}/{3}/{4}/{5}", cnt, mdata.EAF_SAMPLE_TIME1.ToString(), mdata.EAF_SAMPLE_TEMP1, mdata.EAF_SAMPLE_OXYGEN1, mdata.EAF_SAMPLE_CARBON1, mdata.EAF_SAMPLE_ENERGY1);
                                cnt++;
                        }
                        if (cnt > 1)
                        {
                            _log.Info("EAF Sampling data collecting finished ...");
                        }

                    }
                }
                
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex, "GetMeltshopData (EAF Sampling DB) failed. reportno={0}", reportno);                
            }

            return true;
        }



        private static bool GetLFData(int reportno, ref LFData mdata)
        {
            bool flag = false;
            try
            {

                #region SQL
                // collect LF data at REPORT
                const string sql = "SELECT REPORTS.HEAT_ID, REPORTS.DURATION AS REFINING_TIME, REPORTS.START_SLAG_WGT, REPORTS.FINAL_SLAG_WGT, " +
                    "ISNULL((SELECT COUNT(HEAT_ID) FROM REPORTS WHERE AREA_ID = 600 AND HEAT_ID LIKE(SELECT HEAT_ID FROM REPORTS WHERE REPORT_COUNTER = @reportno) GROUP BY HEAT_ID),0) AS SEQ, " +
                    "ISNULL(VW_MI_LF_DAY_REPORT.NUM_OF_TREATMENT,1) AS NUM_OF_TREATMENT, VW_MI_LF_DAY_REPORT.POWER_ON_TIME AS POWER_ON_TIME, VW_MI_LF_DAY_REPORT.ENERGY AS ENERGY, " +
                    "ISNULL((SELECT SUM(STIRRING_PLUG1_AR_TIME) FROM REP_STIRRING_DATA WHERE REPORT_COUNTER = @reportno GROUP BY REPORT_COUNTER),0) AS STIRRING_PLUG1_AR_TIME, " +
                    "ISNULL((SELECT SUM(STIRRING_PLUG2_AR_TIME) FROM REP_STIRRING_DATA WHERE REPORT_COUNTER = @reportno GROUP BY REPORT_COUNTER),0) AS STIRRING_PLUG2_AR_TIME, " +
                    "ISNULL((SELECT SUM(STIRRING_PLUG1_AR_CONS) FROM REP_STIRRING_DATA WHERE REPORT_COUNTER = @reportno GROUP BY REPORT_COUNTER),0) AS STIRRING_PLUG1_AR_CONS, " +
                    "ISNULL((SELECT SUM(STIRRING_PLUG2_AR_CONS) FROM REP_STIRRING_DATA WHERE REPORT_COUNTER = @reportno GROUP BY REPORT_COUNTER),0) AS STIRRING_PLUG2_AR_CONS " +
                    "FROM REPORTS INNER JOIN VW_MI_LF_DAY_REPORT ON REPORTS.REPORT_COUNTER = VW_MI_LF_DAY_REPORT.REPORT_COUNTER " +
                    "WHERE REPORTS.AREA_ID = 600 AND REPORTS.REPORT_COUNTER = @reportno";
                #endregion

                //_log.Debug(sql);

                using (SqlConnection con = new SqlConnection(_conHIS))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.Add("@reportno", SqlDbType.Int).Value = reportno;
                    con.Open();

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.HasRows)
                        {
                            reader.Read();
                            mdata.heat = GetString(reader, "HEAT_ID");
                            mdata.seq = (short)GetInt(reader, "SEQ");

                            mdata.NUM_OF_TREATMENT = (short)GetInt(reader, "NUM_OF_TREATMENT");
                            mdata.REFINING_TIME = GetInt(reader, "REFINING_TIME");
                            mdata.LF_POWER_ONTIME = GetInt(reader, "POWER_ON_TIME");
                            mdata.ENERGY_TOTAL = GetInt(reader, "ENERGY");
                            mdata.STIRRING_PLUG1_AR_TIME = GetInt(reader, "STIRRING_PLUG1_AR_TIME");
                            mdata.STIRRING_PLUG2_AR_TIME = GetInt(reader, "STIRRING_PLUG2_AR_TIME");
                            mdata.STIRRING_PLUG1_AR_CON = GetDouble(reader, "STIRRING_PLUG1_AR_CONS");
                            mdata.STIRRING_PLUG2_AR_CON = GetDouble(reader, "STIRRING_PLUG2_AR_CONS");
                            mdata.START_SLAG_WGT = GetDouble(reader, "START_SLAG_WGT");
                            mdata.FINAL_SLAG_WGT = GetDouble(reader, "FINAL_SLAG_WGT");

                            _log.Info("Data collecting finished ...");
                            flag = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                dbStatus = false;
                _log.Error(ex, "GetLFData failed. reportno={0}", reportno);
            }
            return flag;
        }

        private static bool SendMessage(ref MeltshopData msg)
        {
            string msgHead = string.Empty;
            string msgData = string.Empty;            
            bool flag = false;

            try
            {
                // Set message - Header
                msgHead += "M20RL029";                              //TC Code
                msgHead += "2000";                                  //send factory code
                msgHead += "L02";                                   //sending process code
                msgHead += "2000";                                  //receive factory code
                msgHead += "M20";                                   //receive process code
                msgHead += DateTime.Now.ToString("yyyyMMddHHmmss"); //sending date time
                msgHead += "L3SentryEAFMAN";                        //send program ID
                msgHead += "RM20L02_01".PadRight(19);               //EAI IF ID (Queue name)
                msgHead += "000304".PadRight(31);                   //message length & spare 

                // Set message - Data
                msgData += FixedRightPad(msg.heat.ToString(), 6);       //heat id
                msgData += FixedRightPad(msg.porder.ToString(), 6);     //Production order ID
                msgData += "0";                                         //strand number (not use)
                msgData += "1";                                         //Repeating count (default 1)

                msgData += FixedDigits(msg.eafEE_pre, 1, 8, "eafEE_pre");                //EAF Preparation step electric energy
                msgData += FixedDigits(msg.eafEE_melt1, 1, 8, "eafEE_melt1");              //EAF Melting 1 step electric energy
                msgData += FixedDigits(msg.eafEE_melt2, 1, 8, "eafEE_melt2");              //EAF Melting 2 step electric energy
                msgData += FixedDigits(msg.eafEE_melt3, 1, 8, "eafEE_melt3");              //EAF Melting 3 step electric energy
                msgData += FixedDigits(msg.eafEE_meltExtra, 1, 8, "eafEE_meltExtra");          //EAF Melting Extra step electric energy
                msgData += FixedDigits(msg.eafEE_ref, 1, 8, "eafEE_ref");                //EAF Refining step electric energy

                msgData += FixedDigits(msg.eafModuleFuel_pre, 1, 4, "eafModuleFuel_pre");        //EAF Preparation step total module fuel(NG)
                msgData += FixedDigits(msg.eafModuleFuel_melt1, 1, 4, "eafModuleFuel_melt1");      //EAF Melting 1 step total module fuel(NG)
                msgData += FixedDigits(msg.eafModuleFuel_melt2, 1, 4, "eafModuleFuel_melt2");      //EAF Melting 2 step total module fuel(NG)
                msgData += FixedDigits(msg.eafModuleFuel_melt3, 1, 4, "eafModuleFuel_melt3");      //EAF Melting 3 step total module fuel(NG)
                msgData += FixedDigits(msg.eafModuleFuel_meltExtra, 1, 4, "eafModuleFuel_meltExtra");  //EAF Melting Extra step total module fuel(NG)
                msgData += FixedDigits(msg.eafModuleFuel_ref, 1, 4, "eafModuleFuel_ref");        //EAF Refining step total module fuel(NG)

                msgData += FixedDigits(msg.eafLadleWaitTime, 1, 6, "eafLadleWaitTime");         //EAF Ladle wait time
                msgData += FixedDigits(msg.eafTiltBackTon, 1, 4, "eafTiltBackTon");           //EAF Hot Heel weight

                msgData += msg.EAF_SAMPLE_TIME1.ToString().PadRight(14);            //EAF Sampling datetime
                msgData += FixedDigits(msg.EAF_SAMPLE_TEMP1, 1, 4, "EAF_SAMPLE_TEMP1");              //EAF Sampling Temperature
                msgData += FixedDigits(msg.EAF_SAMPLE_OXYGEN1, 100, 6, "EAF_SAMPLE_OXYGEN1");    //EAF Sampling Oxygen
                msgData += FixedDigits(msg.EAF_SAMPLE_CARBON1, 1000, 6, "EAF_SAMPLE_CARBON1");   //EAF Sampling Carbon
                msgData += FixedDigits(msg.EAF_SAMPLE_ENERGY1, 1, 6, "EAF_SAMPLE_ENERGY1");   //EAF Sampling Energy

                msgData += msg.EAF_SAMPLE_TIME2.ToString().PadRight(14);            //EAF Sampling datetime
                msgData += FixedDigits(msg.EAF_SAMPLE_TEMP2, 1, 4, "EAF_SAMPLE_TEMP2");              //EAF Sampling Temperature
                msgData += FixedDigits(msg.EAF_SAMPLE_OXYGEN2, 100, 6, "EAF_SAMPLE_OXYGEN2");    //EAF Sampling Oxygen
                msgData += FixedDigits(msg.EAF_SAMPLE_CARBON2, 1000, 6, "EAF_SAMPLE_CARBON2");   //EAF Sampling Carbon
                msgData += FixedDigits(msg.EAF_SAMPLE_ENERGY2, 1, 6, "EAF_SAMPLE_ENERGY2");   //EAF Sampling Energy

                msgData += msg.EAF_SAMPLE_TIME3.ToString().PadRight(14);            //EAF Sampling datetime
                msgData += FixedDigits(msg.EAF_SAMPLE_TEMP3, 1, 4, "EAF_SAMPLE_TEMP3");              //EAF Sampling Temperature
                msgData += FixedDigits(msg.EAF_SAMPLE_OXYGEN3, 100, 6, "EAF_SAMPLE_OXYGEN3");    //EAF Sampling Oxygen
                msgData += FixedDigits(msg.EAF_SAMPLE_CARBON3, 1000, 6, "EAF_SAMPLE_CARBON3");   //EAF Sampling Carbon
                msgData += FixedDigits(msg.EAF_SAMPLE_ENERGY3, 1, 6, "EAF_SAMPLE_ENERGY3");   //EAF Sampling Energy

                // Insert database
                flag = InsertInterfaceMessage(msgHead, msgData, "M20RL029", "RM20L02_01");
            }
            catch (Exception ex)
            {
                _log.Error(ex, "SendMessage (EAF, M20RL029) failed. msg={0}", msg);
            }
            return flag;
        }

        private static bool SendMessage(ref LFData msg)
        {
            string msgHead = string.Empty;
            string msgData = string.Empty;            
            bool flag = false;
            
            try
            {
                // Set message - Header
                msgHead += "M20RL045";                              //TC Code
                msgHead += "2000";                                  //send factory code(fixed)
                msgHead += "L04";                                   //sending process code
                msgHead += "2000";                                  //receive factory code
                msgHead += "M20";                                   //receive process code
                msgHead += DateTime.Now.ToString("yyyyMMddHHmmss"); //sending date time
                msgHead += "L3SentryLRFMAN";                        //send program ID
                msgHead += "RM20L04_01".PadRight(19);               //EAI IF ID (Queue name)
                msgHead += "000162".PadRight(31);                   //message length & spare 

                // Set message - Data
                msgData += FixedRightPad(msg.heat, 6);                      //heat id                
                msgData += FixedRightPad(msg.seq.ToString(), 1);            //Repeating count
                msgData += FixedRightPad(msg.NUM_OF_TREATMENT.ToString(), 1);

                msgData += FixedDigits(msg.REFINING_TIME, 1, 6, "REFINING_TIME");                //refining time
                msgData += FixedDigits(msg.LF_POWER_ONTIME, 1, 6, "LF_POWER_ONTIME");              //power on time
                msgData += FixedDigits(msg.ENERGY_TOTAL, 1, 6, "ENERGY_TOTAL");                 //total energy
                msgData += FixedDigits(msg.STIRRING_PLUG1_AR_TIME, 1, 6, "STIRRING_PLUG1_AR_TIME"); //stirring time
                msgData += FixedDigits(msg.STIRRING_PLUG1_AR_CON, 100, 6, "STIRRING_PLUG1_AR_CON"); //stirring concentration

                msgData += FixedDigits(msg.STIRRING_PLUG2_AR_TIME, 1, 6, "STIRRING_PLUG2_AR_TIME"); //stirring time
                msgData += FixedDigits(msg.STIRRING_PLUG2_AR_CON, 100, 6, "STIRRING_PLUG2_AR_CON"); //stirring concentration

                msgData += FixedDigits(msg.START_SLAG_WGT, 1, 6, "START_SLAG_WGT"); //start slag weight
                msgData += FixedDigits(msg.FINAL_SLAG_WGT, 1, 6, "FINAL_SLAG_WGT"); //final slag weight

                // Insert database
                flag = InsertInterfaceMessage(msgHead, msgData, "M20RL045", "RM20L04_01");

            }
            catch (Exception ex)
            {
                _log.Error(ex, "SendMessage (LF, M20RL045) failed");
            }
            return flag;
        }


        private static bool InsertInterfaceMessage(string header, string data, string msgCode, string interfaceId)
        {
            bool flag = false;
            try
            {
                const string sql = "INSERT INTO TT_L2_L3_NEW (HEADER, DATA, MSG_CODE, INTERFACE_ID) " +
                "VALUES (@header, @data, @msgCode, @interfaceId)";
                                
                using (SqlConnection con = new SqlConnection(_conEXT))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.Add("@header", SqlDbType.VarChar).Value = header;
                    cmd.Parameters.Add("@data", SqlDbType.VarChar).Value = data;
                    cmd.Parameters.Add("@msgCode", SqlDbType.VarChar).Value = msgCode;
                    cmd.Parameters.Add("@interfaceId", SqlDbType.VarChar).Value = interfaceId;

                    con.Open();
                    cmd.ExecuteNonQuery();
                    flag = true;
                }
                _log.Debug(" --- MES sent ==> sql[{0}] / header={1}, msgCode={2}, interfaceId={3}", sql, header, msgCode, interfaceId);
            }
            catch (Exception ex)
            {
                _log.Error(ex, "InsertInterfaceMessage failed");
            }
            return flag;
        }

        // DBNull check
        private static string GetString(SqlDataReader reader, string columnName)
        {
            object val = reader[columnName];
            return val == DBNull.Value ? string.Empty : val.ToString().Trim();
        }

        private static int GetInt(SqlDataReader reader, string columnName)
        {
            object val = reader[columnName];
            return val == DBNull.Value ? 0 : Convert.ToInt32(val);
        }

        private static double GetDouble(SqlDataReader reader, string columnName)
        {
            object val = reader[columnName];
            return val == DBNull.Value ? 0.0 : Convert.ToDouble(val);
        }

        private static string FixedRightPad(string value, int length)
        {
            string s = value ?? string.Empty;
            return s.Length > length ? s.Substring(0, length) : s.PadRight(length);
        }


        // FixedDigits method to format a double value into a fixed-width string with scaling and clamping
        private static string FixedDigits(double rawValue, double scale, int width, string fieldName = null)
        {
            long max = (long)Math.Pow(10, width) - 1;
            double scaledDouble = rawValue * scale;

            if (double.IsNaN(scaledDouble) || double.IsInfinity(scaledDouble))
            {
                if (!string.IsNullOrEmpty(fieldName))
                    _log.Warn("Invalid numeric value clamped to 0. field={0}, raw={1}", fieldName, rawValue);
                return new string('0', width);
            }

            long scaled = (long)scaledDouble;
            if (scaled < 0)
            {
                if (!string.IsNullOrEmpty(fieldName))
                    _log.Warn("Negative value clamped to 0. field={0}, raw={1}", fieldName, rawValue);
                scaled = 0;
            }
            else if (scaled > max)
            {
                if (!string.IsNullOrEmpty(fieldName))
                    _log.Warn("Value overflow clamped. field={0}, raw={1}, scaled={2}, max={3}", fieldName, rawValue, scaled, max);
                scaled = max;
            }

            return scaled.ToString().PadLeft(width, '0');
        }
    }
}
