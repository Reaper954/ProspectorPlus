// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using Items.Model;
class Checks3
{
 static int[] iron={2,3,0}; static int glass=1000,err;
 static int Count(uint id){return id==101?iron[0]+iron[1]+iron[2]:glass;}
 static void Take(IEnumerable<ItemDrop> cost){
    foreach(var v in cost){
        if(v.ItemId==102){glass-=v.Quantity;continue;}
        Check(v.ItemId==101);
        int r=v.Quantity+err;
        for(int i=0;i<3;i++){int n=Math.Min(iron[i],r);iron[i]-=n;r-=n;}
    }
 }
 static void Refund(IEnumerable<ItemDrop> items){foreach(var item in items) if(item.ItemId==101)iron[0]+=item.Quantity;else glass+=item.Quantity;}
 static void Check(bool value){if(!value)throw new Exception("FAIL");}
 static string msg;
 static bool Buy(int b,int n){return MiningTree.Buy(b,n,Count,Take,Refund,out msg);}
 static void Main(){
    Check(MiningTree.Drop(101,1,false)==1);
    Check(MiningTree.Drop(101,1,true)==1);
    Check(MiningTree.Drop(101,1,false)==2);
    Check(MiningTree.Drop(101,1,false)==1);
    MiningTree.EndSession();
    Check(MiningTree.Drop(101,1,false)==1);
    MiningTree.EndSession();
    for(int b=0;b<4;b++) for(int n=MiningTree.start[b];n<=MiningTree.max[b];n++){
       MiningTree.active[b]=n;
       Check(MiningTree.Effect(b,n).StartsWith(MiningTree.Label(b,n)));
       if(b==0)Check(MiningTree.Speed()==n/2f);
       if(b==2)Check(MiningTree.Range(10f)*10f==n*5f);
       for(int i=0;i<=255;i++)Check(MiningTree.Drop(101,(byte)i,true)==i);
       MiningTree.active[b]=MiningTree.start[b];
    }
    Console.WriteLine("PASS 48 tier descriptions, laser factors, recycling exclusion, session reset");
    int total=0;Check(MiningTree.max[0]==10 && MiningTree.Label(0,10)=="5x");Check(MiningTree.max[2]==10 && MiningTree.Label(2,10)=="50 m");
    for(int b=0;b<4;b++){
      for(int n=MiningTree.start[b]+1;n<=MiningTree.max[b];n++){
        iron=new int[]{1,3,0}; glass=200;
        Check(!Buy(b,n) && Count(101)==4);
        iron=new int[]{2,3,120};
        Check(!Buy(b,n+1)); if(n-MiningTree.start[b]>=6){glass=0;Check(!Buy(b,n) && Count(101)==125);glass=200;}
        foreach(int delta in new int[]{1,-1}){err=delta;Check(!Buy(b,n) && Count(101)==125 && glass==200);}
        err=0;iron=new int[]{2,3,120};
        Check(Buy(b,n));if(n==MiningTree.start[b]+1)Console.WriteLine(msg);Check(Count(101)==125-5*(n-MiningTree.start[b]));Check(!Buy(b,n));
        Check(MiningTree.active[b]==n);
        total++;
      }
    }
    for (int branch = 0; branch < MiningTree.start.Length; branch++)
    {
        int first = MiningTree.start[branch];
        MiningTree.unlocked[branch] = MiningTree.active[branch] = first;
        iron = new int[3];
        glass = 0;
        Check(!MiningTree.UnlockFree(branch, first + 2, out msg));
        Check(MiningTree.UnlockFree(branch, first + 1, out msg));
        Check(MiningTree.unlocked[branch] == first + 1 && MiningTree.active[branch] == first + 1);
        Check(!MiningTree.UnlockFree(branch, first + 1, out msg));
        Check(Count(101) == 0 && Count(102) == 0);
        Check(!Buy(branch, first + 2));
        iron[0] = 10;
        Check(Buy(branch, first + 2) && Count(101) == 0);
    }
    Console.WriteLine("PASS free upgrades in all four branches, tier order and return to normal pricing");
    for(int j=1;j<=12;j++) Check(MiningTree.Capacity(j)>MiningTree.Capacity(j-1));Check(MiningTree.Capacity(0)==20 && MiningTree.Capacity(12)==255);
    for(int n=3;n<=20;n++){MiningTree.active[1]=n;for(int q=0;q<256;q++)Check(MiningTree.Yield(101,(byte)q)+MiningTree.Yield(101,(byte)q)==Math.Min(q*n,510));}
    Console.WriteLine("PASS "+total+" paid upgrades, split stacks, under/overcharge refunds, duplicate/locked tiers, yield tests");
 }
}
