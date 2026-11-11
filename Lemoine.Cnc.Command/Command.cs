// Copyright (C) 2009-2023 Lemoine Automation Technologies
//
// SPDX-License-Identifier: GPL-2.0-or-later

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Lemoine.Cnc
{
  /// <summary>
  /// Module to run external command to get or set some values
  /// </summary>
  public sealed class Command: Lemoine.Cnc.BaseCncModule, Lemoine.Cnc.ICncModule, IDisposable
  {
    ProcessStartInfo startInfo = new ProcessStartInfo ();

    /// <summary>
    /// Environment variables to set
    /// 
    /// This contains a list of key=value pairs.
    /// 
    /// The first character is the separator used to separate
    /// the different environment variables.
    /// 
    /// For example: " OPC_SERVER=OPC.SINUMERIK.Machineswitch OPC_GATE_HOST=siemens321"
    /// </summary>
    public string EnvironmentVariables {
      set
      {
        if (value.Length == 0) {
          if (log.IsDebugEnabled) {
            log.Debug ("EnvironmentVariables.set: empty parameter, do nothing");
          }
          return;
        }
        else if (value.Length <= 4) {
          log.Warn ($"EnvironmentVariables.set: invalid parameter {value} => do nothing");
          return;
        }
        else {
          string[] variables = value.Split (new char [] {value [0]},
                                            StringSplitOptions.RemoveEmptyEntries);
          foreach (string variable in variables) {
            string[] keyvalue = variable.Split (new char [] {'='}, 2,
                                                StringSplitOptions.None);
            if (keyvalue.Length != 2) {
              log.Warn ($"EnvironmentVariables.set: invalid key=value {variable}");
            }
            else {
              if (log.IsDebugEnabled) {
                log.Debug ($"EnvironmentVariables.set: set {keyvalue [1]} to {keyvalue [0]}");
              }
              try {
                Environment.SetEnvironmentVariable (keyvalue [0], keyvalue [1]);
              }
              catch (Exception ex) {
                log.Error ($"EnvironmentVariables.set: SetEnvironmentVariable failed with {ex}");
              }
            }
          }
        }
      }
    }
    
    /// <summary>
    /// Current directory
    /// </summary>
    public string CurrentDirectory {
      get { return Environment.CurrentDirectory; }
      set { Environment.CurrentDirectory = value; }
    }
    
    /// <summary>
    /// Working directory
    /// </summary>
    public string WorkingDirectory {
      get { return startInfo.WorkingDirectory; }
      set { startInfo.WorkingDirectory = value; }
    }

    #region Constructors / Destructor / ToString methods
    /// <summary>
    /// Description of the constructor
    /// </summary>
    public Command ()
      : base("Lemoine.Cnc.InOut.Command")
    {
      startInfo.CreateNoWindow = true;
      startInfo.RedirectStandardError = true;
      startInfo.RedirectStandardOutput = true;
      startInfo.UseShellExecute = false;
    }
    
    /// <summary>
    /// <see cref="IDisposable.Dispose" />
    /// </summary>
    public void Dispose ()
    {
      // Do nothing special here
      GC.SuppressFinalize (this);
    }
    #endregion

    /// <summary>
    /// Get a string from a command line
    /// </summary>
    /// <param name="param">command line</param>
    /// <returns></returns>
    public string GetString (string param)
    {
      string[] programArguments = param.Split (new char [] {' '}, 2);
      if (programArguments.Length < 1) {
        log.Error ($"GetString: param {param} is not valid");
        throw new ArgumentException ("Invalid param");
      }
      if (log.IsDebugEnabled) {
        log.Debug ($"GetString: set startInfo.FileName to {programArguments [0]}");
      }
      startInfo.FileName = programArguments [0];
      if (programArguments.Length > 1) {
        if (log.IsDebugEnabled) {
          log.Debug ($"GetString: set arguments {programArguments [1]}");
        }
        startInfo.Arguments = programArguments [1];
      }
      else {
        startInfo.Arguments = "";
      }
      
      string standardError;
      string standardOutput;
      using (Process process = Process.Start (startInfo)) {
        using (StreamReader reader = process.StandardError) {
          standardError = reader.ReadToEnd ();
        }
        using (StreamReader reader = process.StandardOutput) {
          standardOutput = reader.ReadToEnd ();
        }
        process.WaitForExit ();
        if (0 != process.ExitCode) {
          log.Error ($"GetString: {startInfo.FileName} {startInfo.Arguments} failed with error {standardError}");
          throw new Exception ("Process failed");
        }
      }
      
      if (log.IsDebugEnabled) {
        log.Debug ($"GetString: {param} returned {standardOutput}");
      }
      return standardOutput;
    }
    
    /// <summary>
    /// Get an int value from a command line
    /// </summary>
    /// <param name="param">command line</param>
    /// <returns></returns>
    public int GetInt (string param)
    {
      return int.Parse (this.GetString (param));
    }
    
    /// <summary>
    /// Get a long value from a command line
    /// </summary>
    /// <param name="param">command line</param>
    /// <returns></returns>
    public long GetLong (string param)
    {
      return long.Parse (this.GetString (param));
    }
    
    /// <summary>
    /// Get a double value from a command line
    /// </summary>
    /// <param name="param">command line</param>
    /// <returns></returns>
    public double GetDouble (string param)
    {
      CultureInfo usCultureInfo = new CultureInfo ("en-US");
      return double.Parse (this.GetString (param),
                           usCultureInfo);
    }
  }
}
