// Copyright (C) 2026 Atsora Solutions
//
// SPDX-License-Identifier: GPL-2.0-or-later

using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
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

    /// <summary>
    /// HTTP client shared by all the MTConnect modules (one client for the process, as recommended).
    /// Its own time out is infinite: the time out of each module applies to each request
    /// </summary>
    static readonly HttpClient s_httpClient = new HttpClient () { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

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

      // Note: the CNC module interface is synchronous and HttpClient has no synchronous Send in .NET Standard 2.0
      return LoadHttpDocumentAsync (uri, this.TimeOutMs).GetAwaiter ().GetResult ();
    }

    /// <summary>
    /// Load the XML document of an HTTP URL
    ///
    /// The behavior of the former HttpWebRequest is kept:
    /// <list type="bullet">
    /// <item>the time out covers the connection, the request and the read of the response</item>
    /// <item>no keep-alive (Connection: close)</item>
    /// <item>a failure (connection, time out, HTTP status that is not a success) raises a <see cref="WebException"/></item>
    /// </list>
    /// </summary>
    /// <param name="uri">absolute HTTP or HTTPS URI</param>
    /// <param name="timeOutMs">time out in ms (Timeout.Infinite: no time out)</param>
    /// <returns></returns>
    async Task<XPathDocument> LoadHttpDocumentAsync (Uri uri, int timeOutMs)
    {
      using (var cancellationTokenSource = new CancellationTokenSource (timeOutMs))
      using (var request = new HttpRequestMessage (HttpMethod.Get, uri)) {
        request.Headers.ConnectionClose = true;
        try {
          // ResponseContentRead: the whole response is read before SendAsync completes, under the time out
          using (var response = await s_httpClient.SendAsync (request, HttpCompletionOption.ResponseContentRead, cancellationTokenSource.Token).ConfigureAwait (false)) {
            if (!response.IsSuccessStatusCode) {
              throw new WebException ($"LoadHttpDocumentAsync: {uri} returned the HTTP status {(int)response.StatusCode} {response.ReasonPhrase}", WebExceptionStatus.ProtocolError);
            }
            using (var stream = await response.Content.ReadAsStreamAsync ().ConfigureAwait (false)) {
              return new XPathDocument (stream);
            }
          }
        }
        catch (OperationCanceledException ex) when (cancellationTokenSource.IsCancellationRequested) {
          throw new WebException ($"LoadHttpDocumentAsync: time out after {timeOutMs} ms for {uri}", ex, WebExceptionStatus.Timeout, null);
        }
        catch (HttpRequestException ex) {
          throw new WebException ($"LoadHttpDocumentAsync: request to {uri} failed", ex, WebExceptionStatus.ConnectFailure, null);
        }
      }
    }
  }
}
