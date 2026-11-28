using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using WhereAreWe;
namespace WhereAreWe.Extended
{
 public static partial class ScummVmBridge
 {
  sealed class QuestPointSource
  {internal int Index,Side,Map,Slot;internal QuestPointSource(int index,int side,int map,int slot){Index=index;Side=side;Map=map;Slot=slot;}}
  sealed class NativeQuestFactMask {internal bool[] Known=new bool[158];internal Point[] Points=new Point[158];internal QuestGoal[] Disks=UnknownDiskGoals();internal byte[] DiskSignature;internal readonly Dictionary<int,QuestGoal> ScriptGoals=new Dictionary<int,QuestGoal>();}
  sealed class DiskEvent
  {
   internal readonly int Map;
   internal readonly byte[] Original;
   internal DiskEvent(int map,byte[] original){Map=map;Original=original;}
  }
  // Darkside event identities from the reviewed German archive fixtures.
  static readonly DiskEvent[] DiskEvents={
   new DiskEvent(57, new byte[]{6,8,3,0,8,9,0,4}),
   new DiskEvent(57, new byte[]{8,8,1,0,8,9,0,4}),
   new DiskEvent(72, new byte[]{3,8,3,0,8,9,0,4}),
   new DiskEvent(72, new byte[]{11,8,1,0,8,9,0,4}),
   new DiskEvent(63, new byte[]{5,5,2,1,20,21,166,0,0,0,0}),
   new DiskEvent(63, new byte[]{9,5,2,1,20,21,166,0,0,0,0}),
   new DiskEvent(67, new byte[]{11,8,1,0,8,9,0,4}),
   new DiskEvent(67, new byte[]{7,4,2,0,8,9,0,4}),
   new DiskEvent(42, new byte[]{0,15,0,2,8,9,0,27}),
   new DiskEvent(42, new byte[]{2,15,0,2,8,9,0,27}),
   new DiskEvent(42, new byte[]{4,15,0,2,8,9,0,27}),
   new DiskEvent(42, new byte[]{8,15,1,2,8,9,0,27}),
   new DiskEvent(42, new byte[]{0,12,3,2,8,9,0,27}),
   new DiskEvent(42, new byte[]{0,10,3,2,8,9,0,27}),
   new DiskEvent(77, new byte[]{0,18,3,0,8,9,0,4}),
   new DiskEvent(77, new byte[]{31,17,1,0,8,9,0,4}),
   new DiskEvent(12, new byte[]{1,7,4,47,8,9,0,50}),
   new DiskEvent(13, new byte[]{10,5,0,45,8,9,0,48}),
   new DiskEvent(15, new byte[]{11,5,1,18,8,9,0,21}),
   new DiskEvent(29, new byte[]{29,13,1,3,8,9,0,55}),
  };

  sealed class ScriptQuestEvent
  {
   internal readonly int Index;
   internal readonly int Side;
   internal readonly DiskEvent Event;
   internal ScriptQuestEvent(int index,int map,byte[] original,int side=1)
   {Index=index;Side=side;Event=new DiskEvent(map,original);}
  }

  // Reviewed events whose reward branch clears the watched opcode.
  static readonly ScriptQuestEvent[] ScriptQuestEvents={
   // Picking a Phirna root grants item 99 and clears the events on its tile.
   new ScriptQuestEvent(0,23,new byte[]{8,2,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(1,24,new byte[]{12,14,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(2,24,new byte[]{5,12,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(3,24,new byte[]{7,12,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(4,24,new byte[]{13,12,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(5,24,new byte[]{6,7,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(6,24,new byte[]{8,7,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(7,24,new byte[]{12,7,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(8,24,new byte[]{12,4,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(9,24,new byte[]{7,2,4,6,12,0,0,21,99},0),
   new ScriptQuestEvent(10,54,new byte[]{7,4,2,0,8,9,0,2},0), // AlacornF4WT40704
   new ScriptQuestEvent(11,20,new byte[]{5,14,4,0,32,0,3},0), // WhistleE4CS0514
   new ScriptQuestEvent(12,24,new byte[]{9,3,2,1,8,9,0,11},0), // ReturnedAlacornF4CS0903
   new ScriptQuestEvent(13,15,new byte[]{12,8,4,1,8,9,0,4},0), // ReturnedSkullD3CS1208
   new ScriptQuestEvent(14,66,new byte[]{2,11,4,12,8,9,0,14},0), // ReturnedTiaraD2CBL30211
   new ScriptQuestEvent(15,10,new byte[]{10,6,1,1,8,9,0,3},0), // ReturnedScarabC2CS1006
   new ScriptQuestEvent(16,10,new byte[]{8,11,3,1,8,9,0,4},0), // ReturnedCrystalsC2CS0811
   new ScriptQuestEvent(17,16,new byte[]{12,3,3,1,8,9,0,4},0), // DeliveredElixirD4CS1203
   new ScriptQuestEvent(18,11,new byte[]{3,8,3,1,8,9,0,4},0), // DeliveredBookC3CS0308
   new ScriptQuestEvent(19,7,new byte[]{9,6,3,1,8,9,0,5},0), // DeliveredRockB3CS0906
   new ScriptQuestEvent(20,1,new byte[]{11,5,0,1,8,9,0,6},0), // DeliveredScrollA1CS1105
   new ScriptQuestEvent(21,3,new byte[]{10,0,0,9,8,9,0,12},0), // TurnInCyclopsA3CS1000
   new ScriptQuestEvent(22,64,new byte[]{8,1,4,11,8,9,0,13},0), // TurnInMirrorD2CBL10801
   new ScriptQuestEvent(23,7,new byte[]{6,3,4,1,8,9,0,4},0), // TurnInTrollLairB3CS0603
   new ScriptQuestEvent(25,71,new byte[]{7,4,4,0,8,9,0,4},0), // FoundXeenSlayerSwordC4ND0704
   // Original offset 525 tracks the conversation gate. The final reward uses a separate world flag.
   new ScriptQuestEvent(24, 60, new byte[]{4,10,4,4,8,9,0,7}), // TurnInDreyfusA3WTL40410
   new ScriptQuestEvent(26, 4, new byte[]{13,15,4,1,8,9,0,8}), // TurnInLunaA4DS1315
   new ScriptQuestEvent(27, 5, new byte[]{12,5,0,0,8,9,0,2}), // TalkedToAmbroseB1DS1205
   new ScriptQuestEvent(28, 42, new byte[]{11,15,4,1,8,9,0,8}), // TurnInSongbirdA4CKL21115
   new ScriptQuestEvent(29, 7, new byte[]{11,4,1,7,8,9,0,9}), // TurnInOgresB3DS1104
   new ScriptQuestEvent(30, 7, new byte[]{7,1,0,7,9,21,156,10}), // TurnInVesparB3DS0701
   new ScriptQuestEvent(31, 8, new byte[]{3,12,0,10,8,9,0,25}), // BringMelon1B4DS0312
   new ScriptQuestEvent(32, 8, new byte[]{3,12,0,12,8,9,0,14}), // BringMelon2B4DS0312
   new ScriptQuestEvent(33, 4, new byte[]{8,4,4,2,20,21,165,0,0,0,0}), // FoundMelon1A4DS0804
   new ScriptQuestEvent(34, 4, new byte[]{14,3,4,2,20,21,165,0,0,0,0}), // FoundMelon2A4DS1403
   new ScriptQuestEvent(35, 4, new byte[]{3,1,4,2,20,21,165,0,0,0,0}), // FoundMelon3A4DS0301
   new ScriptQuestEvent(36, 8, new byte[]{1,4,4,2,20,21,165,0,0,0,0}), // FoundMelon4B4DS0104
   new ScriptQuestEvent(37, 12, new byte[]{1,7,4,47,8,9,0,50}), // TurnInSheewanaC4DS0107
   new ScriptQuestEvent(38, 13, new byte[]{1,8,3,1,8,9,0,9}), // TurnInChaliceD1DS0108
   new ScriptQuestEvent(39, 18, new byte[]{3,12,0,1,8,9,0,7}), // TurnInEctorE2DS0312
   new ScriptQuestEvent(40, 19, new byte[]{13,13,3,1,8,9,0,11}), // TurnInCalebE3DS1313
   new ScriptQuestEvent(41, 24, new byte[]{6,7,4,1,8,9,0,12}), // TurnInJewelF4DS0607
   new ScriptQuestEvent(42, 29, new byte[]{23,27,0,4,8,9,0,13}), // TurnInGettleA4C2327
   new ScriptQuestEvent(43, 29, new byte[]{22,24,3,8,8,9,0,17}), // TurnInJethroA4C2224
   new ScriptQuestEvent(44, 31, new byte[]{20,14,2,4,8,9,0,7}), // TurnInAstraE3S2014
   new ScriptQuestEvent(66,117,new byte[]{6,5,4,1,9,21,146,8}), // Dragon egg reward clears the cell.
   // Basenji scrolls clear their cell after use. Tower brews disable the entry jump.
   new ScriptQuestEvent(67,68,new byte[]{3,13,4,0,32,5,6},0),
   new ScriptQuestEvent(68,68,new byte[]{6,13,4,0,32,5,6},0),
   new ScriptQuestEvent(69,55,new byte[]{5,5,2,0,8,9,0,2},0),
   new ScriptQuestEvent(70,56,new byte[]{5,5,2,0,8,9,0,2},0),
   new ScriptQuestEvent(71,68,new byte[]{3,9,4,0,32,5,7},0),
   new ScriptQuestEvent(72,68,new byte[]{6,9,4,0,32,5,7},0),
   new ScriptQuestEvent(73,55,new byte[]{5,11,0,0,8,9,0,2},0),
   new ScriptQuestEvent(74,56,new byte[]{4,6,3,0,8,9,0,2},0),
   new ScriptQuestEvent(75,55,new byte[]{9,11,0,0,8,9,0,2},0),
   new ScriptQuestEvent(76,56,new byte[]{4,10,3,0,8,9,0,2},0),
   new ScriptQuestEvent(77,56,new byte[]{5,11,0,0,8,9,0,2},0),
   new ScriptQuestEvent(78,57,new byte[]{4,10,3,0,8,9,0,2},0),
   new ScriptQuestEvent(79,57,new byte[]{10,10,1,0,8,9,0,2},0),
   new ScriptQuestEvent(80,70,new byte[]{11,2,4,0,32,5,5},0),
   new ScriptQuestEvent(81,70,new byte[]{12,1,4,0,32,5,5},0),
   new ScriptQuestEvent(82,57,new byte[]{4,6,3,0,8,9,0,2},0),
   new ScriptQuestEvent(83,69,new byte[]{11,4,4,0,32,5,3},0),
   new ScriptQuestEvent(84,70,new byte[]{14,4,4,0,32,5,4},0),
   new ScriptQuestEvent(85,57,new byte[]{10,6,1,0,8,9,0,2},0),
   // One-time strength gains in Burlock, the Cave of Illusion, the Tomb and Darzog's Tower.
   new ScriptQuestEvent(86,63,new byte[]{11,3,4,0,8,9,0,4},0),
   new ScriptQuestEvent(87,42,new byte[]{11,13,1,0,41,32},0),
   new ScriptQuestEvent(88,42,new byte[]{12,1,0,0,41,32},0),
   new ScriptQuestEvent(89,43,new byte[]{3,14,1,0,41,37},0),
   new ScriptQuestEvent(90,44,new byte[]{1,14,3,0,41,39},0),
   new ScriptQuestEvent(91,45,new byte[]{1,14,0,0,41,47},0),
   new ScriptQuestEvent(92,80,new byte[]{9,30,0,0,32,2,2},0),
   new ScriptQuestEvent(93,80,new byte[]{13,30,0,0,32,2,2},0),
   new ScriptQuestEvent(94,80,new byte[]{1,26,3,0,32,2,2},0),
   new ScriptQuestEvent(95,80,new byte[]{7,26,1,0,32,2,2},0),
   new ScriptQuestEvent(96,33,new byte[]{5,7,4,0,8,9,0,2},0),
   new ScriptQuestEvent(97,33,new byte[]{3,4,4,0,8,9,0,2},0),
   new ScriptQuestEvent(98,34,new byte[]{10,26,4,0,8,9,0,2},0),
   new ScriptQuestEvent(99,35,new byte[]{2,1,4,0,8,9,0,2},0),
   new ScriptQuestEvent(100,35,new byte[]{3,1,4,0,8,9,0,2},0),
   new ScriptQuestEvent(101,35,new byte[]{5,1,4,0,8,9,0,2},0),
   new ScriptQuestEvent(102,35,new byte[]{6,1,4,0,8,9,0,2},0),
   new ScriptQuestEvent(103,60,new byte[]{10,6,1,0,32,5,1},0),
   // Kalindra's brews clear the interaction after granting ten strength.
   new ScriptQuestEvent(104,43,new byte[]{8,2,4,0,32,2,7}),
   new ScriptQuestEvent(105,43,new byte[]{9,2,4,0,32,2,7}),
   new ScriptQuestEvent(106,43,new byte[]{8,1,4,0,32,2,7}),
   new ScriptQuestEvent(107,43,new byte[]{9,1,4,0,32,2,7}),
   new ScriptQuestEvent(108,43,new byte[]{9,0,4,0,32,2,7}),
   // Separate entry jumps are cleared after each of the three doses.
   new ScriptQuestEvent(109,73,new byte[]{2,15,0,0,8,9,0,10}),
   new ScriptQuestEvent(110,73,new byte[]{2,15,0,1,8,9,0,9}),
   new ScriptQuestEvent(111,73,new byte[]{2,15,0,2,8,9,0,5}),
   new ScriptQuestEvent(112,74,new byte[]{11,6,2,0,8,9,0,9}),
   new ScriptQuestEvent(113,74,new byte[]{11,6,2,1,8,9,0,8}),
   new ScriptQuestEvent(114,74,new byte[]{11,6,2,2,8,9,0,6}),
   new ScriptQuestEvent(115,82,new byte[]{31,25,1,0,8,9,0,4}),
   new ScriptQuestEvent(116,82,new byte[]{29,17,0,0,8,9,0,4}),
   new ScriptQuestEvent(117,20,new byte[]{13,13,1,3,8,9,0,9}),
   new ScriptQuestEvent(118,30,new byte[]{2,26,4,0,8,9,0,2}),
   new ScriptQuestEvent(119,30,new byte[]{4,26,4,0,8,9,0,2}),
   new ScriptQuestEvent(120,30,new byte[]{2,25,4,0,8,9,0,2}),
   new ScriptQuestEvent(121,30,new byte[]{4,25,4,0,8,9,0,2}),
   // Sandcaster uses five entry jumps, then clears its last reward instruction.
   new ScriptQuestEvent(122,32,new byte[]{30,4,1,1,8,9,0,15}),
   new ScriptQuestEvent(123,32,new byte[]{30,4,1,2,8,9,0,14}),
   new ScriptQuestEvent(124,32,new byte[]{30,4,1,3,8,9,0,13}),
   new ScriptQuestEvent(125,32,new byte[]{30,4,1,4,8,9,0,12}),
   new ScriptQuestEvent(126,32,new byte[]{30,4,1,5,8,9,0,11}),
   new ScriptQuestEvent(127,32,new byte[]{30,4,1,7,12,0,0,45,10}),
   new ScriptQuestEvent(128,69,new byte[]{5,8,4,0,32,5,0},0),
   new ScriptQuestEvent(129,69,new byte[]{7,8,4,0,32,5,0},0),
   new ScriptQuestEvent(130,42,new byte[]{14,13,0,0,41,31},0),
   new ScriptQuestEvent(131,42,new byte[]{4,0,2,0,41,31},0),
   new ScriptQuestEvent(132,43,new byte[]{6,13,0,0,41,33},0),
   new ScriptQuestEvent(133,44,new byte[]{4,7,1,0,41,40},0),
   new ScriptQuestEvent(134,44,new byte[]{10,3,0,0,41,40},0),
   new ScriptQuestEvent(135,80,new byte[]{11,13,0,2,12,0,0,46,5},0),
   new ScriptQuestEvent(136,80,new byte[]{15,13,0,0,32,2,4},0),
   new ScriptQuestEvent(137,33,new byte[]{8,23,4,0,8,9,0,2},0),
   new ScriptQuestEvent(138,33,new byte[]{7,22,4,0,8,9,0,2},0),
   new ScriptQuestEvent(139,34,new byte[]{11,23,4,0,8,9,0,2},0),
   new ScriptQuestEvent(140,60,new byte[]{9,5,2,0,32,5,2},0),
   new ScriptQuestEvent(141,74,new byte[]{10,15,3,0,8,9,0,9}),
   new ScriptQuestEvent(142,74,new byte[]{10,15,3,1,8,9,0,8}),
   new ScriptQuestEvent(143,74,new byte[]{10,15,3,2,8,9,0,6}),
   new ScriptQuestEvent(144,74,new byte[]{14,4,0,0,8,9,0,9}),
   new ScriptQuestEvent(145,74,new byte[]{14,4,0,1,8,9,0,8}),
   new ScriptQuestEvent(146,74,new byte[]{14,4,0,2,8,9,0,6}),
   new ScriptQuestEvent(147,12,new byte[]{6,14,1,3,8,9,0,9}),
   new ScriptQuestEvent(148,31,new byte[]{23,10,2,5,8,9,0,14}),
   new ScriptQuestEvent(149,31,new byte[]{23,10,2,6,8,9,0,13}),
   new ScriptQuestEvent(150,31,new byte[]{23,10,2,0,8,9,0,4}),
   new ScriptQuestEvent(151,31,new byte[]{13,5,2,5,8,9,0,14}),
   new ScriptQuestEvent(152,31,new byte[]{13,5,2,6,8,9,0,13}),
   new ScriptQuestEvent(153,31,new byte[]{13,5,2,0,8,9,0,4}),
   new ScriptQuestEvent(154,31,new byte[]{13,3,0,5,8,9,0,14}),
   new ScriptQuestEvent(155,31,new byte[]{13,3,0,6,8,9,0,13}),
   new ScriptQuestEvent(156,31,new byte[]{13,3,0,0,8,9,0,4}),
   new ScriptQuestEvent(157,69,new byte[]{5,14,4,0,32,5,1},0),
   new ScriptQuestEvent(158,69,new byte[]{7,14,4,0,32,5,1},0),
   new ScriptQuestEvent(159,42,new byte[]{15,6,1,0,41,30},0),
   new ScriptQuestEvent(160,42,new byte[]{1,1,3,0,41,30},0),
   new ScriptQuestEvent(161,43,new byte[]{1,9,0,0,41,34},0),
   new ScriptQuestEvent(162,44,new byte[]{1,3,3,0,41,41},0),
   new ScriptQuestEvent(163,44,new byte[]{10,0,2,0,41,41},0),
   new ScriptQuestEvent(164,80,new byte[]{11,5,2,0,32,2,3},0),
   new ScriptQuestEvent(165,80,new byte[]{15,5,2,0,32,2,3},0),
   new ScriptQuestEvent(166,33,new byte[]{6,21,4,0,8,9,0,2},0),
   new ScriptQuestEvent(167,33,new byte[]{6,20,4,0,8,9,0,2},0),
   new ScriptQuestEvent(168,34,new byte[]{11,25,4,0,8,9,0,2},0),
   new ScriptQuestEvent(169,60,new byte[]{5,5,2,0,32,5,3},0),
   new ScriptQuestEvent(170,43,new byte[]{8,15,4,0,32,2,5}),
   new ScriptQuestEvent(171,43,new byte[]{9,15,4,0,32,2,5}),
   new ScriptQuestEvent(172,43,new byte[]{9,14,4,0,32,2,5}),
   new ScriptQuestEvent(173,73,new byte[]{2,11,2,0,8,9,0,10}),
   new ScriptQuestEvent(174,73,new byte[]{2,11,2,1,8,9,0,9}),
   new ScriptQuestEvent(175,73,new byte[]{2,11,2,2,8,9,0,5}),
   new ScriptQuestEvent(176,74,new byte[]{12,4,0,0,8,9,0,9}),
   new ScriptQuestEvent(177,74,new byte[]{12,4,0,1,8,9,0,8}),
   new ScriptQuestEvent(178,74,new byte[]{12,4,0,2,8,9,0,6}),
   new ScriptQuestEvent(179,82,new byte[]{20,24,2,0,8,9,0,4}),
   new ScriptQuestEvent(180,82,new byte[]{20,11,2,0,8,9,0,4}),
   new ScriptQuestEvent(181,16,new byte[]{6,12,3,3,8,9,0,9}),
   new ScriptQuestEvent(182,33,new byte[]{14,1,4,0,8,9,0,2}),
   new ScriptQuestEvent(183,42,new byte[]{3,6,3,0,41,28},0),
   new ScriptQuestEvent(184,42,new byte[]{8,5,3,0,41,28},0),
   new ScriptQuestEvent(185,44,new byte[]{2,2,2,0,41,42},0),
   new ScriptQuestEvent(186,45,new byte[]{14,10,1,0,41,45},0),
   new ScriptQuestEvent(187,45,new byte[]{11,3,1,0,41,45},0),
   new ScriptQuestEvent(188,80,new byte[]{1,22,3,0,32,2,5},0),
   new ScriptQuestEvent(189,80,new byte[]{7,22,1,0,32,2,5},0),
   new ScriptQuestEvent(190,80,new byte[]{8,17,0,0,32,2,5},0),
   new ScriptQuestEvent(191,33,new byte[]{8,17,4,0,8,9,0,2},0),
   new ScriptQuestEvent(192,33,new byte[]{9,17,4,0,8,9,0,2},0),
   new ScriptQuestEvent(193,33,new byte[]{10,17,4,0,8,9,0,2},0),
   new ScriptQuestEvent(194,34,new byte[]{10,22,4,0,8,9,0,2},0),
   new ScriptQuestEvent(195,119,new byte[]{5,11,0,0,8,9,0,16}),
   new ScriptQuestEvent(196,119,new byte[]{5,11,0,1,8,9,0,15}),
   new ScriptQuestEvent(197,119,new byte[]{5,11,0,2,8,9,0,14}),
   new ScriptQuestEvent(198,119,new byte[]{5,11,0,3,8,9,0,7}),
   new ScriptQuestEvent(199,119,new byte[]{9,11,0,0,8,9,0,16}),
   new ScriptQuestEvent(200,119,new byte[]{9,11,0,1,8,9,0,15}),
   new ScriptQuestEvent(201,119,new byte[]{9,11,0,2,8,9,0,14}),
   new ScriptQuestEvent(202,119,new byte[]{9,11,0,3,8,9,0,7}),
   new ScriptQuestEvent(203,60,new byte[]{4,6,3,0,32,5,4},0),
   new ScriptQuestEvent(204,74,new byte[]{15,15,1,0,8,9,0,9}),
   new ScriptQuestEvent(205,74,new byte[]{15,15,1,1,8,9,0,8}),
   new ScriptQuestEvent(206,74,new byte[]{15,15,1,2,8,9,0,6}),
   new ScriptQuestEvent(207,74,new byte[]{15,3,1,0,8,9,0,9}),
   new ScriptQuestEvent(208,74,new byte[]{15,3,1,1,8,9,0,8}),
   new ScriptQuestEvent(209,74,new byte[]{15,3,1,2,8,9,0,6}),
   new ScriptQuestEvent(210,82,new byte[]{27,31,0,0,8,9,0,4}),
   new ScriptQuestEvent(211,82,new byte[]{26,15,3,0,8,9,0,4}),
   new ScriptQuestEvent(212,82,new byte[]{31,15,2,0,8,9,0,4}),
   new ScriptQuestEvent(213,12,new byte[]{13,4,2,3,8,9,0,9}),
   new ScriptQuestEvent(214,30,new byte[]{20,8,4,0,8,9,0,2}),
   new ScriptQuestEvent(215,30,new byte[]{22,8,4,0,8,9,0,2}),
   new ScriptQuestEvent(216,30,new byte[]{20,7,4,0,8,9,0,2}),
   new ScriptQuestEvent(217,30,new byte[]{22,7,4,0,8,9,0,2}),
   new ScriptQuestEvent(218,30,new byte[]{20,6,4,0,8,9,0,2}),
   new ScriptQuestEvent(219,30,new byte[]{22,6,4,0,8,9,0,2}),
   new ScriptQuestEvent(220,32,new byte[]{29,3,2,1,8,9,0,15}),
   new ScriptQuestEvent(221,32,new byte[]{29,3,2,2,8,9,0,14}),
   new ScriptQuestEvent(222,32,new byte[]{29,3,2,3,8,9,0,13}),
   new ScriptQuestEvent(223,32,new byte[]{29,3,2,4,8,9,0,12}),
   new ScriptQuestEvent(224,32,new byte[]{29,3,2,5,8,9,0,11}),
   new ScriptQuestEvent(225,32,new byte[]{29,3,2,7,12,0,0,48,10}),
   new ScriptQuestEvent(226,33,new byte[]{9,5,4,0,8,9,0,2}),
  };

  public static int NativeQuestScriptGoal(object value,int index)
  {
   var info=value as MM45FileQuestInfo;
   NativeQuestFactMask mask;
   QuestGoal goal;
   if(info!=null&&NativeQuestFactMasks.TryGetValue(info,out mask)&&mask.ScriptGoals.TryGetValue(index,out goal))
    return (int)goal;
   return (int)QuestGoal.BadFile;
  }

  public static object NativeQuestScriptGoals(object value,int first,int last)
  {
   int count=last-first+1;
   var goals=new QuestGoal[count];
   for(int i=0;i<count;i++)goals[i]=(QuestGoal)NativeQuestScriptGoal(value,first+i);
   return goals;
  }

  static QuestGoal ReadDiskEvent(byte[] script,byte[] original)
  {
   if(script==null)return QuestGoal.BadFile;
   QuestGoal result=QuestGoal.BadFile;
   bool found=false;
   for(int at=0;at<script.Length;){
    int length=script[at];
    if(length<5||length>=script.Length-at)return QuestGoal.BadFile;
    int start=at+1;
    if(script[start]==original[0]&&script[start+1]==original[1]&&
       script[start+2]==original[2]&&script[start+3]==original[3]){
     if(found||length!=original.Length)return QuestGoal.BadFile;
     found=true;
     for(int i=5;i<length;i++)if(script[start+i]!=original[i])return QuestGoal.BadFile;
     byte opcode=script[start+4];
     if(opcode==0)result=QuestGoal.Complete;
     else if(opcode==original[4])result=QuestGoal.Incomplete;
    }
    at+=length+1;
   }
   return result;
  }

  static ushort QuestEventResourceId(int map)
  {
   return CcResourceId("MAZE"+(map>=100?"X":"0")+map.ToString("D3")+".EVT");
  }

  static byte[] AttachDiskFacts(MM45FileQuestInfo files,Dictionary<ushort,byte[]> dark,int side,int map,byte[] currentScript,Dictionary<ushort,byte[]> clouds)
  {
   NativeQuestFactMask mask;
   if(!NativeQuestFactMasks.TryGetValue(files,out mask))return null;
   var signature=new byte[DiskEvents.Length+ScriptQuestEvents.Length];
   for(int i=0;i<signature.Length;i++){
    bool diskGoal=i<DiskEvents.Length;
    var entry=diskGoal?DiskEvents[i]:ScriptQuestEvents[i-DiskEvents.Length].Event;
    int eventSide=diskGoal?1:ScriptQuestEvents[i-DiskEvents.Length].Side;
    var archive=eventSide==1?dark:clouds;
    byte[] script=null;
    if(side==eventSide&&map==entry.Map)script=currentScript;
    else if(archive!=null)archive.TryGetValue(QuestEventResourceId(entry.Map),out script);
    var goal=ReadDiskEvent(script,entry.Original);
    if(diskGoal)mask.Disks[i]=goal;
    else mask.ScriptGoals[ScriptQuestEvents[i-DiskEvents.Length].Index]=goal;
    signature[i]=(byte)goal;
   }
   return signature;
  }

  static readonly ConditionalWeakTable<MM45FileQuestInfo,NativeQuestFactMask> NativeQuestFactMasks=new ConditionalWeakTable<MM45FileQuestInfo,NativeQuestFactMask>();
  static readonly QuestPointSource[] QuestPointSources={
   new QuestPointSource(0,1,29,37),
   new QuestPointSource(1,0,78,8),
   new QuestPointSource(2,1,29,0),
   new QuestPointSource(3,1,31,13),
   new QuestPointSource(4,1,31,14),
   new QuestPointSource(5,1,29,20),
   new QuestPointSource(6,1,29,21),
   new QuestPointSource(7,1,29,22),
   new QuestPointSource(8,1,29,23),
   new QuestPointSource(9,1,29,24),
   new QuestPointSource(10,1,29,25),
   new QuestPointSource(11,1,29,26),
   new QuestPointSource(12,1,29,27),
   new QuestPointSource(13,1,29,29),
   new QuestPointSource(14,1,29,10),
   new QuestPointSource(15,1,29,11),
   new QuestPointSource(16,1,29,12),
   new QuestPointSource(17,1,29,13),
   new QuestPointSource(18,1,29,14),
   new QuestPointSource(19,1,29,15),
   new QuestPointSource(20,1,29,16),
   new QuestPointSource(21,1,29,17),
   new QuestPointSource(22,1,29,19),
   new QuestPointSource(23,1,76,1),
   new QuestPointSource(24,1,76,5),
   new QuestPointSource(25,1,76,10),
   new QuestPointSource(26,1,76,14),
   new QuestPointSource(27,1,76,19),
   new QuestPointSource(28,1,76,23),
   new QuestPointSource(29,1,76,0),
   new QuestPointSource(30,1,29,36),
   new QuestPointSource(31,1,29,35),
   new QuestPointSource(32,1,29,34),
   new QuestPointSource(33,1,30,84),
   new QuestPointSource(34,1,121,1),
   new QuestPointSource(35,1,121,2),
   new QuestPointSource(36,1,121,3),
   new QuestPointSource(37,1,121,4),
   new QuestPointSource(38,1,121,5),
   new QuestPointSource(39,1,121,6),
   new QuestPointSource(40,1,121,7),
   new QuestPointSource(41,1,121,8),
   new QuestPointSource(42,1,121,9),
   new QuestPointSource(43,1,121,10),
   new QuestPointSource(44,1,121,11),
   new QuestPointSource(45,1,121,12),
   new QuestPointSource(46,1,121,13),
   new QuestPointSource(47,1,121,14),
   new QuestPointSource(48,1,121,15),
   new QuestPointSource(49,1,121,16),
   new QuestPointSource(50,1,121,17),
   new QuestPointSource(51,1,121,18),
   new QuestPointSource(52,1,121,19),
   new QuestPointSource(53,1,121,20),
   new QuestPointSource(54,1,121,21),
   new QuestPointSource(55,1,121,22),
   new QuestPointSource(56,1,121,23),
   new QuestPointSource(57,1,121,24),
   new QuestPointSource(58,1,121,25),
   new QuestPointSource(59,1,121,26),
   new QuestPointSource(60,1,121,27),
   new QuestPointSource(61,1,121,28),
   new QuestPointSource(62,1,121,29),
   new QuestPointSource(63,1,121,30),
   new QuestPointSource(64,1,121,31),
   new QuestPointSource(65,1,121,32),
   new QuestPointSource(66,1,121,33),
   new QuestPointSource(67,1,121,34),
   new QuestPointSource(68,1,121,35),
   new QuestPointSource(69,1,121,36),
   new QuestPointSource(70,1,121,37),
   new QuestPointSource(71,1,121,38),
   new QuestPointSource(72,1,121,39),
   new QuestPointSource(73,1,121,40),
   new QuestPointSource(74,1,121,41),
   new QuestPointSource(75,1,121,42),
   new QuestPointSource(76,1,121,43),
   new QuestPointSource(77,1,121,44),
   new QuestPointSource(78,1,121,45),
   new QuestPointSource(79,1,121,46),
   new QuestPointSource(80,1,121,47),
   new QuestPointSource(81,1,121,48),
   new QuestPointSource(82,1,121,49),
   new QuestPointSource(83,1,121,50),
   new QuestPointSource(84,1,121,51),
   new QuestPointSource(85,1,121,52),
   new QuestPointSource(86,1,121,53),
   new QuestPointSource(87,1,121,54),
   new QuestPointSource(88,1,121,55),
   new QuestPointSource(89,1,121,56),
   new QuestPointSource(90,1,121,57),
   new QuestPointSource(91,1,121,58),
   new QuestPointSource(92,1,121,59),
   new QuestPointSource(93,1,121,60),
   new QuestPointSource(94,1,121,61),
   new QuestPointSource(95,1,121,62),
   new QuestPointSource(96,1,121,63),
   new QuestPointSource(97,1,121,64),
   new QuestPointSource(98,1,121,65),
   new QuestPointSource(99,1,121,66),
   new QuestPointSource(100,1,121,67),
   new QuestPointSource(101,1,121,68),
   new QuestPointSource(102,1,121,69),
   new QuestPointSource(103,1,121,70),
   new QuestPointSource(104,1,121,71),
   new QuestPointSource(105,1,121,72),
   new QuestPointSource(106,1,121,73),
   new QuestPointSource(107,1,121,74),
   new QuestPointSource(108,1,121,75),
   new QuestPointSource(109,1,121,76),
   new QuestPointSource(110,1,121,77),
   new QuestPointSource(111,1,121,78),
   new QuestPointSource(112,1,121,79),
   new QuestPointSource(113,1,121,80),
   new QuestPointSource(114,1,121,81),
   new QuestPointSource(115,1,121,82),
   new QuestPointSource(116,1,121,83),
   new QuestPointSource(117,1,121,84),
   new QuestPointSource(118,1,121,85),
   new QuestPointSource(119,1,121,86),
   new QuestPointSource(120,1,121,87),
   new QuestPointSource(121,1,121,88),
   new QuestPointSource(122,1,121,89),
   new QuestPointSource(123,1,123,0),
   new QuestPointSource(124,1,123,1),
   new QuestPointSource(125,1,123,2),
   new QuestPointSource(126,1,123,3),
   new QuestPointSource(127,0,29,27),
   new QuestPointSource(128,1,83,6),
   new QuestPointSource(129,1,83,7),
   new QuestPointSource(130,1,83,8),
   new QuestPointSource(131,1,83,9),
   new QuestPointSource(132,1,83,10),
   new QuestPointSource(133,1,83,11),
   new QuestPointSource(134,1,83,12),
   new QuestPointSource(135,1,83,13),
   new QuestPointSource(136,1,77,0),
   new QuestPointSource(137,1,77,1),
   new QuestPointSource(138,1,77,2),
   new QuestPointSource(139,1,77,3),
   new QuestPointSource(140,1,77,4),
   new QuestPointSource(141,1,77,5),
   new QuestPointSource(142,1,77,6),
   new QuestPointSource(143,1,77,7),
   new QuestPointSource(144,1,77,8),
   new QuestPointSource(145,1,81,2),
   new QuestPointSource(146,1,81,6),
   new QuestPointSource(147,1,50,9),
   new QuestPointSource(148,1,50,21),
   new QuestPointSource(149,1,50,33),
   new QuestPointSource(150,1,50,45),
   new QuestPointSource(151,1,50,0),
   new QuestPointSource(152,1,83,0),
   new QuestPointSource(153,1,83,1),
   new QuestPointSource(154,1,83,2),
   new QuestPointSource(155,1,83,3),
   new QuestPointSource(156,1,83,4),
   new QuestPointSource(157,1,83,5),
  };
  // Ordinals are retained; positions are never matched by coordinates or species.
  internal static Point[] ParseQuestMobPositions(byte[] bytes)
  {
   if(bytes==null||bytes.Length>1048576)return null;
   var mob=ParseBaseMob(bytes);
   if(mob==null)return null;
   var points=new Point[mob.Monsters.Count];
   for(int i=0;i<points.Length;i++)
   {
    var row=mob.Monsters[i];
    if(row[2]>=16||mob.Sprites[row[2]]==255||row[3]>3)return null;
    var position=new Point(unchecked((sbyte)row[0]),unchecked((sbyte)row[1]));
    if(!ScriptedMonsterReserve(position)&&(position.X>31||position.Y>31))return null;
    points[i]=new Point(row[0],row[1]);
   }
   return points;
  }
  static bool IsQuestReserve(Point position)
  {return ScriptedMonsterReserve(new Point(unchecked((sbyte)position.X),unchecked((sbyte)position.Y)));}
  public static bool IsNativeQuestFacts(object value)
  {NativeQuestFactMask mask;var files=value as MM45FileQuestInfo;return files!=null&&NativeQuestFactMasks.TryGetValue(files,out mask);}
  public static Point NativeQuestPoint(object value,int index)
  {
   NativeQuestFactMask mask;var files=value as MM45FileQuestInfo;
   return files!=null&&NativeQuestFactMasks.TryGetValue(files,out mask)&&index>=0&&index<158&&mask.Known[index]?mask.Points[index]:Global.NullPoint;
  }
  public static QuestGoal NativeQuestAlive(object value,int index){return NativeQuestPositionGoal(value,index,false);}
  public static QuestGoal NativeQuestDead(object value,int index){return NativeQuestPositionGoal(value,index,true);}
  public static int NativeQuestAliveValue(object value,int index){return (int)NativeQuestAlive(value,index);}
  public static int NativeQuestDeadValue(object value,int index){return (int)NativeQuestDead(value,index);}
  public static object NativeQuestEnergyDiskArray(object value){return NativeQuestEnergyDisks(value);}
  public static QuestGoal[] NativeQuestEnergyDisks(object value){
   NativeQuestFactMask mask;
   var facts=value as MM45FileQuestInfo;
   return facts!=null&&NativeQuestFactMasks.TryGetValue(facts,out mask)?(QuestGoal[])mask.Disks.Clone():UnknownDiskGoals();
  }
  static byte[] NativeQuestDiskSignature(MM45FileQuestInfo files){
   NativeQuestFactMask mask;
   return NativeQuestFactMasks.TryGetValue(files,out mask)?mask.DiskSignature:null;
  }
  static QuestGoal[] UnknownDiskGoals(){
   var result=new QuestGoal[20];for(int i=0;i<result.Length;i++)result[i]=QuestGoal.BadFile;return result;
  }
  static MM45FileQuestInfo EmptyNativeQuestFileInfo(){return BuildNativeQuestPositionFacts(null,null,-1,-1,null);}
  static QuestGoal NativeQuestPositionGoal(object value,int index,bool dead)
  {
   NativeQuestFactMask mask;var files=value as MM45FileQuestInfo;
   if(files==null||!NativeQuestFactMasks.TryGetValue(files,out mask)||index<0||index>=158||!mask.Known[index])return QuestGoal.BadFile;
   return ((mask.Points[index].X>31)==dead)?QuestGoal.Complete:QuestGoal.Incomplete;
  }
  internal static MM45FileQuestInfo BuildNativeQuestPositionFacts(Dictionary<ushort,byte[]> clouds,Dictionary<ushort,byte[]> dark,int currentSide,int currentMap,Point[] current)
  {
   var files=new MM45FileQuestInfo();var mask=new NativeQuestFactMask();
   for(int i=0;i<158;i++)mask.Points[i]=Global.NullPoint;
   var cache=new Dictionary<int,Point[]>();
   Func<int,int,Point[]> mapPoints=delegate(int side,int map){
    if(side==currentSide&&map==currentMap)return current;
    int key=side*256+map;Point[] found;if(cache.TryGetValue(key,out found))return found;
    var archive=side==0?clouds:dark;byte[] mob;
    string name="MAZE"+(map>=100?"X":"0")+map.ToString("D3")+".MOB";
    found=archive!=null&&archive.TryGetValue(CcResourceId(name),out mob)?ParseQuestMobPositions(mob):null;
    cache[key]=found;return found;
   };
   foreach(var source in QuestPointSources)
   {
    var positions=mapPoints(source.Side,source.Map);
    if(positions==null||source.Slot<0||source.Slot>=positions.Length)continue;
    var position=positions[source.Slot];
    // Bark scripts park the solved dials and lever at 100/100. The first dial also starts solved at 33/33.
    bool barkMarkerSet=position.X==position.Y&&
     (position.X==100&&source.Index>=23&&source.Index<=29||position.X==33&&source.Index==23);
    if(IsQuestReserve(position)&&!barkMarkerSet)continue;
    mask.Points[source.Index]=position;mask.Known[source.Index]=true;
   }
   // Grouped original consumers inspect these arrays directly, so publish only
   // complete verified groups; partial groups stay explicitly NullPoint.
   FillQuestPointGroup(files.WaterDragons,mapPoints(0,(int)MM4Map.D3Surface),0);
   FillQuestPointGroup(files.SpiritBones,mapPoints(0,(int)MM4Map.A3Winterkill),0);
   FillQuestPointGroup(files.PolterFools,mapPoints(0,(int)MM4Map.A3Winterkill),20);
   FillQuestPointGroup(files.GhostRiders,mapPoints(0,(int)MM4Map.A3Winterkill),40);
   var field=typeof(MM45FileQuestInfo).GetField("m_points",BindingFlags.Instance|BindingFlags.NonPublic);
   if(field==null)return new MM45FileQuestInfo();field.SetValue(files,mask.Points);
   files.Valid=false;NativeQuestFactMasks.Add(files,mask);return files;
  }
  static void FillQuestPointGroup(Point[] target,Point[] source,int start)
  {
   for(int i=0;i<target.Length;i++)target[i]=Global.NullPoint;
   if(source==null||start<0||start>source.Length-target.Length)return;
   for(int i=0;i<target.Length;i++)if(IsQuestReserve(source[start+i]))return;
   Array.Copy(source,start,target,0,target.Length);
  }
  public static MM45FileQuestInfo CreateNativeQuestFileInfo(object hacker)
  {
   try
   {
    var state=Current(hacker);
    if(state==null)return EmptyNativeQuestFileInfo();
    var before=ReadCombat(hacker);
    var scriptsBefore=ReadNativeScripts(hacker);
    var archives=ReadNativeQuestArchives(hacker);
    if(archives==null||!SameReadContext(state,archives.SnapshotState as State,true))return EmptyNativeQuestFileInfo();

    Point[] points=null;
    var after=ReadCombat(hacker);
    if(before!=null&&after!=null&&before.GameMode==0&&after.GameMode==0&&
       before.MonsterSide==after.MonsterSide&&
       before.Engine==after.Engine&&before.MonsterArray==after.MonsterArray&&
       SameReadContext(state,before.PartyState,true)&&SameReadContext(state,after.PartyState,true)&&
       SameQuestMonsterPositions(before.MonsterData,after.MonsterData)){
     var bytes=NativeMonsterPositionBytes(before.MonsterData);
     if(bytes!=null){
      points=new Point[bytes.Length/4];
      for(int i=0;i<points.Length;i++)points[i]=new Point(bytes[i*4],bytes[i*4+1]);
     }
    }

    var scriptsAfter=ReadNativeScripts(hacker);
    if(!SameReadContext(state,Current(hacker),true))return EmptyNativeQuestFileInfo();
    bool stable=scriptsBefore!=null&&scriptsAfter!=null&&
     SameReadContext(state,scriptsBefore.State,true)&&SameReadContext(state,scriptsAfter.State,true)&&
     SameBytes(scriptsBefore.Packed,scriptsAfter.Packed);
    var files=BuildNativeQuestPositionFacts(archives.Clouds,archives.Dark,state.Side,state.Map,points);
    NativeQuestFactMask mask;
    if(state.German&&archives.Dark!=null&&NativeQuestFactMasks.TryGetValue(files,out mask))
     mask.DiskSignature=AttachDiskFacts(files,archives.Dark,state.Side,state.Map,stable?scriptsAfter.Packed:null,archives.Clouds);
    return files;
   }catch{return EmptyNativeQuestFileInfo();}
  }
  static bool SameQuestMonsterPositions(byte[] a,byte[] b){
   if(a==null||b==null||a.Length!=b.Length||a.Length%72!=0)return false;
   for(int i=0;i<a.Length;i+=72){for(int j=0;j<4;j++)if(a[i+j]!=b[i+j])return false;for(int j=8;j<16;j++)if(a[i+j]!=b[i+j])return false;}
   return true;
  }
 }
}
