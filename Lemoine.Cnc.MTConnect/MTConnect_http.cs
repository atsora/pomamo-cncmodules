// Copyright (C) 2026 Atsora Solutions
//
// SPDX-License-Identifier: GPL-2.0-or-later

using System;
using System.Net;
using System.Xml.XPath;

namespace Lemoine.Cnc
{
  /// <summary>
  /// MTConnect input module: HTTP requests
  /// </summary>
  public partial class MTConnect
  {
    static readonly string TIMEOUT_KEY = "Cnc.MTConnect.TimeOut";
    static readonly TimeSpan TIMEOUT_DEFAULT = TimeSpan.FromSeconds (10);

    int? m_timeOutMs = null;

    /// <summary>
    /// Time out in ms of the HTTP requests to the MTConnect agent,
    /// to connect and to read the response.
    ///
    /// Default is the value of the config key Cnc.MTConnect.TimeOut, 10 s by default
    /// </summary>
    public int TimeOutMs
    {
      get => m_timeOutMs ?? (int)Lemoine.Info.ConfigSet.LoadAndGet (TIMEOUT_KEY, TIMEOUT_DEFAULT).TotalMilliseconds;
      set { m_timeOutMs = value; }
    }

    /// <summary>
    /// Load the XML document at the specified URL.
    ///
    /// For an HTTP URL, the request has a short time out and does not use keep-alive,
    /// so that a connection that was lost does not block the acquisition
    /// and a new connection is established once the agent is reachable again
    /// </summary>
    /// <param name="url"></param>
    /// <returns></returns>
    XPathDocument LoadDocument (string url)
    {
      var uri = new Uri (url, UriKind.RelativeOrAbsolute);
      if (!uri.IsAbsoluteUri || ((uri.Scheme != Uri.UriSchemeHttp) && (uri.Scheme != Uri.UriSchemeHttps))) {
        // For example a local file
        return new XPathDocument (url);
      }

      var timeOutMs = this.TimeOutMs;
      var request = (HttpWebRequest)WebRequest.Create (uri);
      request.Timeout = timeOutMs;
      request.ReadWriteTimeout = timeOutMs;
      request.KeepAlive = false;
      using (var response = request.GetResponse ())
      using (var stream = response.GetResponseStream ()) {
        return new XPathDocument (stream);
      }
    }
  }
}
