using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;

namespace BTokenGUI.Models;

public partial class Network
{
  public string Name { get; }
  public ObservableCollection<Peer> Peers { get; } = [];
  public ObservableCollection<Peer> PeersOutbound { get; } = [];
  public ObservableCollection<Peer> ConnectionsInbound { get; } = [];

  const string CONNECTION_OUTBOUND = "OUTBOUND";
  public const int COUNT_CELLS = 250;
  public const int COUNT_SLOTS = 8;
  const int SECONDS_TIMEOUT_HANDSHAKE = 60;

  Dictionary<string, List<string>> IPsPartsBlocks = [];
  Dictionary<string, List<string>> IPsPartsBlocksRejected = [];
  Dictionary<string, List<string>> IPsTXsSent = [];
  HashSet<string> HashesTXSentShown = [];

  public Network(string name)
  {
    Name = name;
  }

  public void Update(JsonElement peers)
  {
    HashSet<string> iPs = peers.EnumerateArray().Select(peer => peer.GetProperty("ip").GetString()).ToHashSet();

    foreach (Peer peer in Peers.Where(peer => !iPs.Contains(peer.IP)).ToList())
    {
      Peers.Remove(peer);
      PeersOutbound.Remove(peer);
    }

    foreach (JsonElement peerJSON in peers.EnumerateArray())
    {
      string iP = peerJSON.GetProperty("ip").GetString();
      Peer peer = Peers.FirstOrDefault(p => p.IP == iP);

      if (peer == null)
      {
        if (peerJSON.GetProperty("connection").GetString() == CONNECTION_OUTBOUND)
          peer = new Peer(iP);
        else
          peer = ConnectionsInbound.FirstOrDefault(c => c.IP == iP && !c.IsLeaving) ?? new Peer(iP);

        Peers.Add(peer);
      }

      peer.Update(peerJSON);
    }

    foreach (Peer peer in Peers.Where(peer => peer.Connection == CONNECTION_OUTBOUND).Except(PeersOutbound).ToList())
      PeersOutbound.Add(peer);
  }

  public void UpdateInbound(JsonElement inbound)
  {
    foreach (Peer connection in ConnectionsInbound.Where(c => c.IsLeaving).ToList())
      ConnectionsInbound.Remove(connection);

    List<string> queue = ReadIPs(inbound, "queue");
    List<string> slotsSegments = ReadIPs(inbound, "slotsSegments");
    List<string> slotsBlocks = ReadIPs(inbound, "slotsBlocks");

    foreach (string iP in queue.Where(iP => !ConnectionsInbound.Any(c => c.IP == iP && c.IndexQueue >= 0)).ToList())
      ConnectionsInbound.Add(new Peer(iP) { IndexQueue = queue.IndexOf(iP) });

    foreach (Peer peer in Peers.Except(PeersOutbound).Except(ConnectionsInbound).ToList())
      ConnectionsInbound.Add(peer);

    foreach (Peer connection in ConnectionsInbound)
    {
      bool isPeer = Peers.Contains(connection);

      if (connection.IndexQueue >= 0)
      {
        connection.IndexQueue = isPeer ? -1 : queue.IndexOf(connection.IP);
        connection.TimeQueued = DateTime.UtcNow;
      }

      if (connection.IndexQueue >= 0)
        continue;

      if (connection.IndexCell < 0)
        connection.IndexCell = Enumerable.Range(0, COUNT_CELLS).Except(ConnectionsInbound.Select(c => c.IndexCell)).DefaultIfEmpty(-1).First();

      connection.IsLeaving = !isPeer
        && (connection.Connection != null || queue.Contains(connection.IP) || DateTime.UtcNow - connection.TimeQueued > TimeSpan.FromSeconds(SECONDS_TIMEOUT_HANDSHAKE));
    }

    List<Peer> peersInbound = ConnectionsInbound.Where(c => !c.IsLeaving && Peers.Contains(c)).ToList();

    AssignSlots(peersInbound, slotsSegments, peer => peer.IndexSlotSegments, (peer, index) => peer.IndexSlotSegments = index);
    AssignSlots(peersInbound, slotsBlocks, peer => peer.IndexSlotBlocks, (peer, index) => peer.IndexSlotBlocks = index);
  }

  public void UpdateBlocks(JsonElement blocksAssembled, JsonElement blocksRejected = default)
  {
    IPsPartsBlocks = ReadIPsPartsBlocks(blocksAssembled);
    IPsPartsBlocksRejected = ReadIPsPartsBlocks(blocksRejected);
  }

  static Dictionary<string, List<string>> ReadIPsPartsBlocks(JsonElement blocks)
  {
    Dictionary<string, List<string>> iPsPartsBlocks = [];

    if (blocks.ValueKind == JsonValueKind.Array)
      foreach (JsonElement block in blocks.EnumerateArray())
        iPsPartsBlocks[block.GetProperty("hash").GetString()] = block.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("ip").GetString()).ToList();

    return iPsPartsBlocks;
  }

  public void UpdateTXsSent(JsonElement tXsSent)
  {
    IPsTXsSent = [];

    foreach (JsonElement tXSent in tXsSent.EnumerateArray())
      IPsTXsSent[tXSent.GetProperty("hash").GetString()] = tXSent.GetProperty("ips").EnumerateArray().Select(iP => iP.GetString()).ToList();

    HashesTXSentShown.IntersectWith(IPsTXsSent.Keys);
  }

  public List<(string Hash, List<string> IPs)> TakeTXsSentNew(Func<string, bool> isReady)
  {
    List<(string Hash, List<string> IPs)> tXsSentNew = IPsTXsSent
      .Where(tXSent => !HashesTXSentShown.Contains(tXSent.Key) && isReady(tXSent.Key))
      .Select(tXSent => (tXSent.Key, tXSent.Value))
      .ToList();

    HashesTXSentShown.UnionWith(tXsSentNew.Select(tXSent => tXSent.Hash));

    return tXsSentNew;
  }

  public List<string> GetIPsParts(string hashBlock)
  {
    return IPsPartsBlocks.GetValueOrDefault(hashBlock);
  }

  public IEnumerable<(string Hash, List<string> IPsParts)> GetBlocksRejected()
  {
    return IPsPartsBlocksRejected.Select(block => (block.Key, block.Value));
  }

  static List<string> ReadIPs(JsonElement inbound, string nameList)
  {
    return inbound.ValueKind == JsonValueKind.Object ? inbound.GetProperty(nameList).EnumerateArray().Select(iP => iP.GetString()).ToList() : [];
  }

  static void AssignSlots(List<Peer> peersInbound, List<string> iPsServed, Func<Peer, int> getIndexSlot, Action<Peer, int> setIndexSlot)
  {
    foreach (Peer peer in peersInbound.Where(peer => !iPsServed.Contains(peer.IP)))
      setIndexSlot(peer, -1);

    foreach (Peer peer in peersInbound.Where(peer => iPsServed.Contains(peer.IP) && getIndexSlot(peer) < 0))
      setIndexSlot(peer, Enumerable.Range(0, COUNT_SLOTS).Except(peersInbound.Select(getIndexSlot)).DefaultIfEmpty(-1).First());
  }
}
