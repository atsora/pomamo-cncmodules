// Copyright (C) 2009-2023 Lemoine Automation Technologies
// Copyright (C) 2026 Atsora Solutions
//
// SPDX-License-Identifier: GPL-2.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Xml;
using System.Xml.XPath;

namespace Lemoine.Cnc
{
  /// <summary>
  /// MTConnect input module
  /// </summary>
  public partial class MTConnect
  {
    List<string> m_blocks = new List <string> ();
    bool m_hasBlocks = false;
    Hashtable m_blockValues = new Hashtable ();
    string m_blockInstance = ""; // empty is for unknown
    long m_blockNextSequence = 0; // 0 is for unknown
    string m_programName = null;
    
    /// <summary>
    /// Get an integer value in the blocks
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    public int GetBlockValueInt (string key)
    {
      string latestBlock = GetBlock (key);
      if (null != latestBlock) {
        string[] parts = latestBlock.Split ('=');
        if (2 == parts.Length) {
          int v = int.Parse (parts [2]);
          if (log.IsDebugEnabled) {
            log.Debug ($"GetBlockValueInt: about to add a new value {v} from line {latestBlock} for key {key}");
          }
          this.m_blockValues [key] = v;
        }
      }
      
      int result = (int) this.m_blockValues [key];
      if (log.IsDebugEnabled) {
        log.Debug ($"GetBlockValueInt: return {result} for key {key}");
      }
      return result;
    }
    
    /// <summary>
    /// Get the latest block that contains the given key.
    /// If no such block has been found, null is returned.
    /// 
    /// The syntax of a key is: [Key]= Value
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    string GetBlock (string key)
    {
      GetBlocks ();
      
      string result = null;
      foreach (string block in this.m_blocks) {
        if (block.Contains (String.Format ("[{0}]", key))) {
          result = block;
        }
      }
      
      return result;
    }
    
    void GetBlocks ()
    {
      // 0. Check if it has not been done before
      if (true == m_hasBlocks) {
        log.Debug ("GetBlocks: " +
                   "blocks are already known");
        return;
      }
      
      // 1. Blocks are not known yet, clean blocks
      m_blocks.Clear ();
      
      // 2. Set the XPaths
      string instanceXPath = "//Header/@instanceId";
      if (m_mtconnectStreamsPrefix.Length > 0) {
        instanceXPath = String.Format ("//{0}:Header/@instanceId",
                                       m_mtconnectStreamsPrefix);
      }
      string nextSequenceXPath = "//Header/@nextSequence";
      if (m_mtconnectStreamsPrefix.Length > 0) {
        nextSequenceXPath = String.Format ("//{0}:Header/@nextSequence",
                                           m_mtconnectStreamsPrefix);
      }
      
      // 3. Initialize blockInstance and blockNextSequence if needed
      long nextSequence = 0;
      if (0 == m_blockNextSequence) {
        try {
          nextSequence = GetLong (nextSequenceXPath);
        }
        catch (Exception ex) {
          log.Warn ($"Start: could not read nextSequence value xpath={nextSequenceXPath}, {ex}, => use the default 0 instead");
        }
      }
      try {
        string instance = GetString (instanceXPath);
        if (log.IsDebugEnabled) {
          log.Debug ($"Start: got instance {instance}");
        }
        if (!instance.Equals (this.m_blockInstance)) {
          log.Info ($"Start: instance was updated from {this.m_blockInstance} to {instance}");
          this.m_blockNextSequence = nextSequence;
          this.m_blockInstance = instance;
          this.m_blockValues.Clear ();
        }
      }
      catch (Exception ex) {
        log.Warn ($"Start: could not read the instanceId xpath={instanceXPath}, {ex}");
      }
      
      // 4. Read the blocks
      try {
        // 4.a) Make the URL
        string baseUrl = Url.Substring (0, Url.IndexOf ("current"));
        string blockUrl = String.Format ("{0}sample?path={1}&from={2}",
                                         baseUrl,
                                         this.m_blockPath,
                                         this.m_blockNextSequence);
        // 4.b) Parse the result
        var blockDocument = new XmlDocument ();
        blockDocument.Load (blockUrl);
        XmlNamespaceManager blockXmlnsManager = null;
        XPathNavigator blockPathNavigator = blockDocument.CreateNavigator ();
        if (m_xmlns.Count == 0) {
          if (0 == m_mtconnectStreamsPrefix.Length) {
            blockXmlnsManager = null;
            log.Info ("GetBlocks: no namespace for MTConect Streams");
          }
          else {
            blockXmlnsManager = new XmlNamespaceManager (blockPathNavigator.NameTable);
            blockXmlnsManager.AddNamespace (m_mtconnectStreamsPrefix,
                                            DEFAULT_MTCONNECTSTREAMS_NAMESPACE);
            log.Info ($"GetBlocks: use default namespace {DEFAULT_MTCONNECTSTREAMS_NAMESPACE} for MTConnect Streams Prefix {m_mtconnectStreamsPrefix}");
          }
        }
        else {
          blockXmlnsManager = new XmlNamespaceManager (blockPathNavigator.NameTable);
          foreach (DictionaryEntry i in m_xmlns) {
            blockXmlnsManager.AddNamespace (i.Key.ToString (),
                                            i.Value.ToString ());
          }
        }
        // 4.c) Check the Instance
        XPathNavigator node;
        if (null != blockXmlnsManager) {
          node = blockPathNavigator.SelectSingleNode (instanceXPath,
                                                      blockXmlnsManager);
        }
        else {
          node = blockPathNavigator.SelectSingleNode (instanceXPath);
        }
        string instance = GetValidValue (node, instanceXPath);
        if (0 == this.m_blockInstance.Length) {
          if (log.IsDebugEnabled) {
            log.Debug ($"GetBlocks: set instance={instance} sequence={0} to replace an empty instance");
          }
          this.m_blockInstance = instance;
          this.m_blockNextSequence = 0;
          this.m_blockValues.Clear ();
        }
        else if (!this.m_blockInstance.Equals (instance)) {
          log.Info ($"GetBlocks: instance was updated from {this.m_blockInstance} to {instance}");
          this.m_blockInstance = instance;
          this.m_blockNextSequence = 0;
          this.m_blockValues.Clear ();
          throw new Exception ("Updated instance"); // Try again the next time
        }
        // 4.d) Get the blocks
        XPathNodeIterator it;
        if (null != blockXmlnsManager) {
          it = blockPathNavigator.Select (this.m_blockXPath, blockXmlnsManager);
        }
        else {
          it = blockPathNavigator.Select (this.m_blockXPath);
        }
        foreach (XPathNavigator blockNode in it) {
          if ( (null != blockNode) && (!blockNode.Value.Equals (UNAVAILABLE))) {
            this.m_blocks.Add (blockNode.Value);
          }
        }
        // 4.e) Update this.blockNextSequence
        if (null != blockXmlnsManager) {
          node = blockPathNavigator.SelectSingleNode (nextSequenceXPath,
                                                      blockXmlnsManager);
        }
        else {
          node = blockPathNavigator.SelectSingleNode (nextSequenceXPath);
        }
        string sequence = GetValidValue (node, nextSequenceXPath);
        this.m_blockNextSequence = long.Parse (sequence);
        // 4.f) Job done, set hasBlocks to true
        m_hasBlocks = true;
      }
      catch (Exception ex) {
        log.Error ($"GetBlocks: {ex}");
        throw;
      }
      
      return;
    }
  }
}
