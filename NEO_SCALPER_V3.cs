using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
namespace cAlgo.Robots {
[Robot(TimeZone=TimeZones.UTC, AccessRights=AccessRights.None)]
public class NEO_SCALPER_V3 : Robot {
[Parameter("Lots",DefaultValue=0.01,MinValue=0.01)] public double Lots {get;set;}
[Parameter("Target USD",DefaultValue=0.70,MinValue=0.01)] public double Target {get;set;}
[Parameter("Risk USD",DefaultValue=0.40,MinValue=0.01)] public double Risk {get;set;}
[Parameter("Max spread / stop",DefaultValue=0.25,MinValue=0.01,MaxValue=0.5)] public double SpreadRatio {get;set;}
private Bars m1,m5;
private ExponentialMovingAverage fast1,slow1,fast5,slow5;
private AverageTrueRange atr;
private string label;
private int losses,wins,closed;
private double net,previous;
private DateTime lastEntry,lastRetry;
private bool blocked,halted;
protected override void OnStart(){
 if(Account.IsLive || Account.Asset.Name!="USD"){Print("Demo USD account required");Stop();return;}
 label="NEO_V3_"+SymbolName;
 m1=MarketData.GetBars(TimeFrame.Minute);m5=MarketData.GetBars(TimeFrame.Minute5);
 fast1=Indicators.ExponentialMovingAverage(m1.ClosePrices,9);slow1=Indicators.ExponentialMovingAverage(m1.ClosePrices,21);
 fast5=Indicators.ExponentialMovingAverage(m5.ClosePrices,9);slow5=Indicators.ExponentialMovingAverage(m5.ClosePrices,21);
 atr=Indicators.AverageTrueRange(m1,14,MovingAverageType.Exponential);
 Positions.Closed+=Closed;
 foreach(var p in Positions.FindAll(label,SymbolName)) if(!p.StopLoss.HasValue || !p.TakeProfit.HasValue) blocked=true;
}
protected override void OnTick(){
 var mid=(Symbol.Bid+Symbol.Ask)/2;var impulse=mid-previous;previous=mid;
 var positions=Positions.FindAll(label,SymbolName);
 if(positions.Length>0){
 foreach(var p in positions){
 if(blocked || !p.StopLoss.HasValue || !p.TakeProfit.HasValue || p.NetProfit>=Target || p.NetProfit<=-Risk){
 if((Server.Time-lastRetry).TotalSeconds<1)continue;
 lastRetry=Server.Time;var result=ClosePosition(p);if(!result.IsSuccessful){blocked=true;Print("Close failed: {0}",result.Error);}
 }
 }return;
 }
 if(blocked){blocked=false;lastEntry=Server.Time;}
 if(halted || losses>=3 || m1.Count<30 || m5.Count<30 || (Server.Time-lastEntry).TotalSeconds<15)return;
 var volume=Symbol.NormalizeVolumeInUnits(Symbol.QuantityToVolumeInUnits(Lots),RoundingMode.Down);
 if(volume<Symbol.VolumeInUnitsMin || volume>Symbol.VolumeInUnitsMax || Symbol.PipValue<=0)return;
 var sl=Risk/(volume*Symbol.PipValue);var tp=Target/(volume*Symbol.PipValue);
 var spread=(Symbol.Ask-Symbol.Bid)/Symbol.PipSize;
 var volatility=atr.Result.Last(1)/Symbol.PipSize;
 if(spread>sl*SpreadRatio || volatility<spread*2 || volatility>sl*8 || Math.Abs(impulse)<Symbol.TickSize)return;
 bool buy=fast1.Result.Last(1)>slow1.Result.Last(1)&&fast5.Result.Last(1)>slow5.Result.Last(1)&&impulse>0&&mid>fast1.Result.Last(1);
 bool sell=fast1.Result.Last(1)<slow1.Result.Last(1)&&fast5.Result.Last(1)<slow5.Result.Last(1)&&impulse<0&&mid<fast1.Result.Last(1);
 if(!buy&&!sell)return;
 lastEntry=Server.Time;
 var trade=ExecuteMarketOrder(buy?TradeType.Buy:TradeType.Sell,SymbolName,volume,label,sl,tp);
 if(!trade.IsSuccessful){Print("Entry failed: {0}",trade.Error);return;}
 if(!trade.Position.StopLoss.HasValue||!trade.Position.TakeProfit.HasValue)blocked=true;
}
private void Closed(PositionClosedEventArgs e){
 if(e.Position.Label!=label||e.Position.SymbolName!=SymbolName)return;
 closed++;net+=e.Position.NetProfit;
 if(e.Position.NetProfit>0){wins++;losses=0;}else if(e.Position.NetProfit<0){losses++;}else losses=0;
 if(losses>=3)halted=true;
 Print("Closed={0} Wins={1} WinRate={2:F2}% Net={3:F2} ConsecutiveLosses={4} Halted={5}",closed,wins,100.0*wins/closed,net,losses,halted);
}
protected override void OnStop(){Positions.Closed-=Closed;}
}
}