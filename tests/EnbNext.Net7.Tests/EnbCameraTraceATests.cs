namespace EnbNext.Net7.Tests;

/// <summary>What retail's own listing does; <see cref="EnbCameraTestWorld"/> replays it.</summary>
internal static class EnbCameraTraceATests
{
    internal const string Trace = """
        # waits then follows
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 b9073631 445a143d c4f69aa5 43fb8638 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 1ecace10 447117ca c4f9988b 43ffaab3 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 da18201b 4485d87e c4fd0dbd 44023a2c beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 ca47ee48 44943237 c5006474 4404cf72 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 dfaabc16 44a32260 c5025598 44077fcc beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 d7ed58c2 44b26478 c5045163 440a3ee5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 6a9e6086 44c1d28e c50652e6 440d05e9 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 0145ad18 44d15819 c5085776 440fd125 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 b68d4820 44e0ea18 c50a5da5 44129e9f beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 408488c5 44f082b0 c50c64ae 44156d4a beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        chase -1.2 2.25 -0.4 0.05 1
        run 10 17
        = 1 85d25fb8 450a2f02 c50c52cb 44020d5f be436db4 3f0095cd 3f42430b bebc6ffb - -
        run 10 17
        = 1 3a81d0e4 451624c5 c50d0d3d 43f2b731 bd9e866c 3f1832a5 3f3e99f5 be965633 - -
        run 10 17
        = 1 32c3c9c6 451fe93c c50e31b7 43ea7ea2 3b8d760c 3f26720a 3f38e092 be71b2c7 - -
        run 10 17
        = 1 93fd7add 4528b742 c50f9aec 43e73ea8 3d7ea75f 3f2f2b8b 3f334d88 be45ef6e - -
        run 10 17
        = 1 8e5c35f7 45310eac c511341d 43e705dc 3dd2b008 3f34a040 3f2e9e4f be262333 - -
        run 10 17
        = 1 479e6862 453929a3 c512ef4c 43e8c04d 3e06a086 3f381d89 3f2af16d be0f4a23 - -
        run 10 17
        = 1 4ab4f7e0 4541247d c514c273 43ebc471 3e1b360c 3f3a650f 3f282a6e bdfdf21c - -
        run 10 17
        = 1 39060159 45490dab c516a653 43efa4a3 3e29b25b 3f3be951 3f261d13 bde6b8ed - -
        run 10 17
        = 1 ab5ac9bf 4550ecd2 c51895c1 43f41850 3e33e71f 3f3cef9d 3f249e57 bdd63adb - -
        run 10 17
        = 1 fd10f3f8 4558c621 c51a8d1d 43f8eeef 3e3b19e9 3f3da2f4 3f238a13 bdca8847 - -
        set moved 1
        chase 2.4 7 0.6 -0.1 1
        run 10 33
        = 1 651212a6 45740702 c541edfb 441f690e 3f11fbbf 3ea9ebc1 3e3415a7 3f3b074d - -
        run 10 33
        = 1 f22b1204 457f0b07 c54a1d47 44278458 3f11659b 3e4b4cba 3d5d03f4 3f4c039c - -
        run 10 33
        = 1 3d0f10e8 4583b112 c54d28d4 442b33a6 3f10c7a7 3e33f07c 3d0974dc 3f4e19ae - -
        run 10 33
        = 1 1d722893 4587a433 c54f5b98 442e2871 3f10aa09 3e301288 3cf758c1 3f4e6c95 - -
        run 10 33
        = 1 f4616700 458b8e08 c5516aa4 4430fe81 3f10a510 3e2f6f4f 3cf2cdd8 3f4e7a1c - -
        run 10 33
        = 1 807151f4 458f7656 c55373ce 4433cf80 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 0466f579 45935e63 c5557bff 44369faa 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 23af9076 45974663 c5578406 44396fb0 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 4d078562 459b2e63 c5598c06 443c3fb0 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 927f96f2 459f1663 c55b9406 443f0fb0 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        set moved 0
        run 10 33
        = 1 17b35d04 45a0c8f4 c55c7600 44404895 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 d20d45a4 45a3a159 c55df0c5 44425508 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 4570163f 45a714e0 c55fbc35 4444d12c 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        run 10 33
        = 1 2650cea7 45aacd69 c561ab86 44477efe 3f10a4c4 3e2f658f 3cf28862 3f4e7aea - -
        # without a ship
        run 10 100
        = 0 07716245 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 100
        = 0 07716245 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 10 100
        = 1 13c10623 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        gone 9
        run 10 100
        = 1 fd287319 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - 2b,2b,2b,2b,2b,2b,2b,2b,2b,2b
        run 10 100
        = 1 fd287319 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - 2b,2b,2b,2b,2b,2b,2b,2b,2b,2b
        ev 1
        run 10 100
        = 0 c7d94e89 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 c7d94e89 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        obj 9 1 30 1 1 1
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 46737bed 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 100
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        # turns with the ship
        obj 9 1 30 1.5 -2.25 0.75
        turns 9 0 0 100 6 2 0 0.4 0.004
        chase 0 3 0.25 0.1 1
        run 10 16
        = 1 9ba9c964 c338834a c2a1a492 431ba7f4 3f0aac2a beb9ef35 bed1bcea 3f234bc1 - -
        run 10 16
        = 1 b8f6548c c328983a c29b52f1 431ba71b 3f0b27a5 beb88260 becef6ab 3f242c15 - -
        run 10 16
        = 1 e5ff421f c30c9077 c29063e8 431ba656 3f0c0245 beb5eceb becb1dd0 3f255d2e - -
        run 10 16
        = 1 8f8f7559 c2cc292a c2816ffe 431ba5b0 3f0d1d8e beb27bef bec678c7 3f26c3ce - -
        run 10 16
        = 1 8468105d c25da0a9 c25e90ea 431ba529 3f0e6322 beae66e2 bec13a33 3f284bdd - -
        run 10 16
        = 1 d6d06b6b c02d0842 c2356855 431ba4c0 3f0fc2ae bea9d5ea bebb86bc 3f29e6aa - -
        run 10 16
        = 1 bbe69d75 42591a2c c208a635 431ba46f 3f11305f bea4e642 beb5792c 3f2b8990 - -
        run 10 16
        = 1 4023f597 42e47527 c1b268b3 431ba432 3f12a3b8 be9fad56 beaf2533 3f2d2ce2 - -
        run 10 16
        = 1 72b2b1ee 43303d78 c11ecc9c 431ba405 3f141695 be9a3ae3 bea89961 3f2ecb22 - -
        run 10 16
        = 1 dc74a426 436faf75 4037470c 431ba3e3 3f158488 be949a98 bea1e08d 3f30605a - -
        run 10 16
        = 1 1ad0da4c 439812e3 4180014a 431ba3ca 3f16ea70 be8ed52a be9b02df 3f31e9bc - -
        run 10 16
        = 1 b436f5a4 43b8acd4 41eb946f 431ba3b6 3f1845fe be88f115 be940679 3f33653b - -
        run 10 16
        = 1 63fce5c1 43d98e2d 422cbb6b 431ba3aa 3f19958c be82f34c be8cf00f 3f34d15c - -
        run 10 16
        = 1 55249d7a 43faa762 4264c9d1 431ba3a0 3f1ad7e3 be79bf1d be85c346 3f362d0f - -
        run 10 16
        = 1 5f1354af 440df6fc 428ef90d 431ba396 3f1c0c25 be6d71a1 be7d05fe 3f37778f - -
        chase 0.5 3 0.25 0.1 0
        run 10 16
        = 1 90e68156 4428f95a 429c789d 431ba5ae 3f20bf59 be3171d6 be3d85fe 3f3c5ecb - -
        run 10 16
        = 1 65be838a 443fe526 42b0e1d1 431ba711 3f23850c be018e9b be0a71d4 3f3f2e6b - -
        run 10 16
        = 1 f868c013 44548f3e 42ca4b03 431ba807 3f252543 bdb5c3e8 bdc1ab50 3f40c560 - -
        run 10 16
        = 1 b04eb84a 4467e8c4 42e78ef3 431ba8b3 3f261372 bd6c454e bd79226c 3f41a264 - -
        run 10 16
        = 1 b5db9b23 447a76f0 4303f34e 431ba92f 3f269287 bd013416 bd03ba8a 3f420d9c - -
        run 10 16
        = 1 50c3200b 44864369 43156037 431ba988 3f26c996 bc139cf6 bbec57aa 3f423044 - -
        run 10 16
        = 1 54962c5a 448f2326 4327d6e5 431ba9c9 3f26cf90 3c32869c 3c762a04 3f4221fb - -
        run 10 16
        = 1 c51ae3bd 4497e893 433b2ca6 431ba9f7 3f26b212 3ceca6db 3d1088bf 3f41f053 - -
        run 10 16
        = 1 4097c6ad 44a09c31 434f4058 431baa19 3f26791f 3d3a4e59 3d5da021 3f41a304 - -
        run 10 16
        = 1 0a9df3f7 44a94334 4363f83e 431baa32 3f262980 3d7a1c60 3d933314 3f413e6b - -
        ev 1
        run 10 16
        = 0 bf922b48 44a94334 4363f83e 431baa32 3f262980 3d7a1c60 3d933314 3f413e6b - -
        run 10 16
        = 0 47dd4d13 44a94334 4363f83e 431baa32 3f262980 3d7a1c60 3d933314 3f413e6b - -
        ev 22
        run 10 16
        = 1 5cb834fd 44d6e008 43ac1eb3 431baa77 3f234e22 3e0ab6ff 3e21413a 3f3dd74a - -
        run 10 16
        = 1 680dd5b8 44d939e7 43af6941 431baa77 3f230ab3 3e0f965a 3e26eb45 3f3d88e3 - -
        run 10 16
        = 1 63f18c06 44dd34e8 43b5080b 431baa77 3f22a39f 3e16b77a 3e2f34f7 3f3d1110 - -
        run 10 16
        = 1 a68c568c 44e28ac8 43bca2aa 431baa77 3f221e06 3e1f756d 3e395e90 3f3c75c1 - -
        run 10 16
        = 1 fd5bdedf 44e8e454 43c5c6b4 431baa77 3f217d4f 3e29585b 3e44dcbe 3f3bbae9 - -
        # jumps
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        chase 0 3 0.25 0.1 1
        run 10 16
        = 1 065d868c 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 1 b51212a9 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 1 b51212a9 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        fixed 9 9000 -2000 300 0 0 0.6 0.8 0 0 0
        run 10 16
        = 1 ef61a369 460babd6 c50a1490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 ef61a369 460babd6 c50a1490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 ef61a369 460babd6 c50a1490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        fixed 9 9000 -2100 300 0 0 0.6 0.8 40 0 0
        run 10 16
        = 1 e40b8c6b 460cb686 c50bbf45 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 0f90d4f2 46101c4c c50d7931 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 57339ffc 46152ae3 c50eb1c8 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 c4d1178a 461afa59 c50f6ccb 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 29902b1f 462112e4 c50fd5de 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 f0a279e3 46274550 c5100f9b 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 90c42505 462d80ac c5102f16 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 f532427b 4633bf17 c5104036 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 06537c2d 4639fe8e c5104981 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 5b1b55d5 46403e5f c5104e8f 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 094fd76a 46467e4f c510514e 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 401cb586 464cbe4a c51052ca 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        set view 0
        run 10 16
        = 1 328e3619 465cebd6 c5105490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 cd8af28b 46632bd6 c5105490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        run 10 16
        = 1 0161a387 46696bd6 c5105490 43b1d53c 3f2544d2 bdbce0ee bddb91e3 3f401fa7 - -
        # in the way: half way
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0.5
        run 10 17
        = 1 af17dab5 44a7a765 c5029105 43ab788b beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 99a91f85 44b746c1 c50498e8 43b10e40 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 e088c107 44c6e6c1 c506a0e7 43b6ae34 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 40be0017 44d663c4 c509793c 43b3eee4 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 9a1d5aee 44e604a9 c50b8254 43b983e4 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 c57d92b0 44f5a4aa c50d8a55 43bf23d5 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 0709a8dc 45029cb0 c50ee390 43c68f4e bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 4d52ba37 450a6d9d c510e511 43cc4200 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 19f8dc81 45123da7 c512ecd3 43d1e2b5 bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: very near
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0.01
        run 10 17
        = 1 ac8a729d 44a7a701 c50290f4 43ab7248 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 d8315247 44b746c1 c50498e7 43b10e38 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 0773ee74 44c6e6c1 c506a0e7 43b6ae34 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 40be0017 44d663c4 c509793c 43b3eee4 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 9a1d5aee 44e604a9 c50b8254 43b983e4 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 c57d92b0 44f5a4aa c50d8a55 43bf23d5 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 0709a8dc 45029cb0 c50ee390 43c68f4e bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 4d52ba37 450a6d9d c510e511 43cc4200 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 19f8dc81 45123da7 c512ecd3 43d1e2b5 bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: touching the ship
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0.12
        run 10 17
        = 1 a7b864cc 44a7a70b c50290f5 43ab72f3 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 c9dbf022 44b746c1 c50498e7 43b10e38 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 0773ee74 44c6e6c1 c506a0e7 43b6ae34 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 40be0017 44d663c4 c509793c 43b3eee4 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 9a1d5aee 44e604a9 c50b8254 43b983e4 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 c57d92b0 44f5a4aa c50d8a55 43bf23d5 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 0709a8dc 45029cb0 c50ee390 43c68f4e bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 4d52ba37 450a6d9d c510e511 43cc4200 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 19f8dc81 45123da7 c512ecd3 43d1e2b5 bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: inside
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0
        run 10 17
        = 1 ac8a729d 44a7a701 c50290f4 43ab7248 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 d8315247 44b746c1 c50498e7 43b10e38 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 0773ee74 44c6e6c1 c506a0e7 43b6ae34 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 40be0017 44d663c4 c509793c 43b3eee4 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 9a1d5aee 44e604a9 c50b8254 43b983e4 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 c57d92b0 44f5a4aa c50d8a55 43bf23d5 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 0709a8dc 45029cb0 c50ee390 43c68f4e bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 4d52ba37 450a6d9d c510e511 43cc4200 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 19f8dc81 45123da7 c512ecd3 43d1e2b5 bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: grazing
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0.9999
        run 10 17
        = 1 02ec5bcf 445a2d2d c4f69db9 43fb72fa beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 777e492a 447140bb c4f99d96 43ff8a18 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 ee5d1b7a 4485f196 c4fd13e9 44022564 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 34bb4777 44ab3ce6 c506eb09 43c89bc6 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 a7edf23b 44c3c47f c50b8ed6 43b3654b bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 eb9962a5 44d70d45 c50ea945 43adfdf1 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 a9443184 44f072d1 c50ed49a 43bb1849 bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 6b0a472d 45020b66 c51018b9 43c3caf8 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 27020e18 450aae9f c511d03b 43caae3d bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: it comes and goes
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 1 0.6 1 1 0.3
        run 10 17
        = 1 aebac751 44a6f80c c5027b42 43ac5e54 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 4a3f879e 44b7448b c504987d 43b0e9bf beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 1b4cf275 44c6e472 c506a079 43b6881a beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 43fef0c1 44d6615f c5097630 43b40cd1 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 b5b41e03 44e60498 c50b823f 43b984ad bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 af49ef44 44f5a4aa c50d8a55 43bf23d9 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 3eb350b4 45029c30 c50ee754 43c68489 bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 3ea56e6b 450a6d90 c510e56e 43cc40f4 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 7f8cc396 45123da6 c512ecda 43d1e29f bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: it comes nearer
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 0.9 0.85 0.8 0.75 0.7 0.65 0.6 0.55 0.5 0.45 0.4 0.35 0.3
        run 10 17
        = 1 172c749c 44a7a9a6 c5029170 43ab9c2e beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 b4a5ad37 44b64646 c50478bb 43b1ff71 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 4f3a69ba 44c36d8e c50631a4 43ba4040 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 08aa2294 44d4ac51 c5099505 43b278a6 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 c0aaaa8c 44e604a5 c50b824f 43b98412 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 150b8e32 44f5a4aa c50d8a55 43bf23d6 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 182ab9f8 45029c8e c50ee48d 43c68c7b bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 8972b2f1 450a01cd c510d09f 43cbe012 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 b44b588f 45123da6 c512ecd4 43d1e2b2 bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way: a hit now and then
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 12.5 -3.25 1.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 e14cefd0 443ec16c c4f30d50 43f69b25 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 71e337e8 4448aaaf c4f45729 43f863da beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        hits 1 1 1 1 1 1 1 1 1 0.2
        run 10 17
        = 1 7ff2f089 449f4ed3 c5018910 43b7ce0b beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 64b0051e 44b53898 c50456ca 43b2db85 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 342b70cd 44c5b5f0 c5067a2f 43b74215 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set moved 1
        chase 1.3 2 -0.4 0.05 1
        run 10 17
        = 1 b0d4356c 44d655ba c50964a7 43b4af28 bf2000b2 3e99cb3f 3f113737 bee37579 - -
        run 10 17
        = 1 15ff64d1 44e6033a c50b807b 43b99525 bf38f40f 3e8a261b 3ef2dcec bed95c3f - -
        run 10 17
        = 1 b114e9bf 44f5a48a c50d8a2d 43bf2551 bf42329e 3e82e9f8 3eddde44 bed3f6ff - -
        chase 1.3 0.2 -0.4 0.05 1
        run 10 17
        = 1 48d7ed9c 45029a7d c50ef637 43c65a78 bf45d0f4 3e7f9f54 3ed50406 bed18a9d - -
        run 10 17
        = 1 f6b0a5be 450a6d1f c510e870 43cc3851 bf4745d3 3e7d0734 3ed156e5 bed082b5 - -
        run 10 17
        = 1 3c1752ab 45123d93 c512ed56 43d1e13d bf47ddd3 3e7bf441 3ecfd24c bed014b3 - -
        # in the way of the bridge
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        set view 0
        hits 0.4 0.7
        chase 0 3 0.25 0.1 1
        run 10 16
        = 1 e2cdf974 44643310 c4fa0000 43a12218 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 1 b2db8630 44643310 c4fa0000 43a12218 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 1 b2db8630 44643310 c4fa0000 43a12218 3eec192c beec192b bf093b2e 3f093b2e - -
        # it leans
        obj 9 1 30 1.5 -2.25 0.75
        turns 9 0 0 100 6 2 0 0.4 0.004
        bank 9 0.5
        chase 0 3 0.25 0.1 1
        run 10 16
        = 1 9ba9c964 c338834a c2a1a492 431ba7f4 3f0aac2a beb9ef35 bed1bcea 3f234bc1 - -
        run 10 16
        = 1 b8f6548c c328983a c29b52f1 431ba71b 3f0b27a5 beb88260 becef6ab 3f242c15 - -
        run 10 16
        = 1 e5ff421f c30c9077 c29063e8 431ba656 3f0c0245 beb5eceb becb1dd0 3f255d2e - -
        run 10 16
        = 1 8f8f7559 c2cc292a c2816ffe 431ba5b0 3f0d1d8e beb27bef bec678c7 3f26c3ce - -
        run 10 16
        = 1 8468105d c25da0a9 c25e90ea 431ba529 3f0e6322 beae66e2 bec13a33 3f284bdd - -
        hits 0.6 1 0.4
        run 10 16
        = 1 b5798b98 43a40014 42d056b1 42d1421b 3f0fc2ae bea9d5ea bebb86bc 3f29e6aa - -
        run 10 16
        = 1 244b3f01 43bd5d32 42ec225c 42d3fe65 3f11305f bea4e642 beb5792c 3f2b8990 - -
        run 10 16
        = 1 4e4cd288 43e06700 430ea074 42d12ba4 3f12a3b8 be9fad56 beaf2533 3f2d2ce2 - -
        chase 0.5 3 0.25 0.1 0
        run 10 16
        = 1 bfe0cef9 4400919f 431b5444 42d21e1a 3f193bdd be83a3ce be916672 3f341ae7 - -
        run 10 16
        = 1 9032b8ef 440e1821 43274d46 42d51833 3f1d8e5c be59f7b1 be724eb5 3f3896d7 - -
        run 10 16
        = 1 4499d122 441ef0d5 4341e3c1 42d25b87 3f207520 be3500c9 be4a6300 3f3b9165 - -
        # at the edge of the sector
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 900 -400 40 0.1 0.2 -0.3 0.92736185 12.5 -9.25 3.125
        limits -50 60 -500 -600 1000 500
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 d852f48b 4425987d c3b487b6 436e294d beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 60a923d5 44295be5 c3c23ca4 4370e053 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 15e39428 442c5dd9 c3d36c4d 43730bc9 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 9e217301 442e8137 c3dfb2c0 437496ae beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 8a557154 443014c7 c3e8bf9b 4375b9d3 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 1ab373bf 443146b5 c3ef9bef 43769688 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        fixed 9 -900 700 -90 0 0 0 1 9 -9 1
        run 10 17
        = 1 ebc52b9b c3717b94 428c6406 42cf09b6 becdaefd 3ebb6801 3f2ae253 bf024ca3 - -
        run 10 17
        = 1 daa2e70d c3f0900b 4350b3c4 4286e717 bee1e833 3ec006be 3f1bb8fd bf0af55f - -
        run 10 17
        = 1 19ffb87d c41360c4 4382939f 424c8dd9 beef5d63 3ec29110 3f106597 bf108f64 - -
        run 10 17
        = 1 d6b051a4 c4228bce 43855096 4228071f bef86f0e 3ec3fe7d 3f081b20 bf143fd9 - -
        run 10 17
        = 1 bb623a1c c42b86fb 437882f4 4215559e befe9d68 3ec4d143 3f021beb bf16b809 - -
        run 10 17
        = 1 7ffdaa8f c42d2735 4355b95d 42112029 bf016efe 3ec54e59 3efb9b55 bf1864f5 - -
        # the ship is hidden
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        pic 9 ship 0 0 0 0 0 0 1
        hides 1
        run 5 16
        = 1 a2bd1ae3 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff hidden.9 -
        run 5 16
        = 1 55f5eb5d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 1
        run 2 16
        = 0 e8c78b6d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff seen.9 -
        ev 22
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff hidden.9 -
        hides 0
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        obj 10 1 30 0 0 0
        fixed 10 1000 -2000 300 0 0 0 1 0 0 0
        pic 10 other 0 0 0 0 0 0 1
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        hides 1
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        set player 10
        ev 1
        run 2 16
        = 0 e8c78b6d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff seen.9 -
        ev 22
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff hidden.10 -
        run 2 16
        = 1 138ccca5 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        # told at once while it waits
        run 3 16
        = 0 92449768 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        ev 1
        run 2 16
        = 0 e3b3f845 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        ev 0
        run 2 16
        = 0 e3b3f845 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 3 16
        = 1 991c4be3 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 3 16
        = 1 19d81a7d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 1
        run 3 16
        = 1 7d166b34 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 3 16
        = 1 19d81a7d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 0
        run 3 16
        = 1 7d166b34 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 3 16
        = 1 19d81a7d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        # told while it waits
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 3 16
        = 1 991c4be3 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 1
        run 2 16
        = 0 e8c78b6d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 0
        run 3 16
        = 1 7d166b34 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 3 16
        = 1 19d81a7d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 1
        run 3 16
        = 0 9b02172c 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 3 16
        = 0 9b02172c 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        # the ship goes while it waits
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 3 16
        = 1 991c4be3 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        ev 1
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        gone 9
        run 2 200
        = 0 751e4239 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 0 eb7efb0d 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 1 5123c5fc 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        run 10 200
        = 1 b664f525 44674000 c4fa0000 43960000 3effffff beffffff beffffff 3effffff - -
        # nearer than the ship is large
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        hits 0.5
        chase 0.3 0.2 0.2 0.05 1
        run 5 17
        = 1 c78ee4f3 44767d29 c4fa8b06 43977d72 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 5 17
        = 1 7e5bbfd8 44767d29 c4fa8b06 43977d72 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 5 17
        = 1 7e5bbfd8 44767d29 c4fa8b06 43977d72 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 5 17
        = 1 7e5bbfd8 44767d29 c4fa8b06 43977d72 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        # behind no ship
        run 2 16
        = 0 e3b3f845 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        ev 22
        run 2 16
        = 1 003eef45 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - 1e,2b,2b
        run 2 16
        = 1 003eef45 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - 2b,2b
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 3 16
        = 1 f4f3ac3d 43a64c35 c433c802 42d7bcd0 3d65d930 bd65d930 bd65d930 3f7ec9b6 - -
        run 3 16
        = 1 cf2a1d92 43f5255d c48482e6 431f037a 3dda40b5 bdda40b5 bdda40b5 3f7b99e6 - -
        # events that are not there
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        chase 0 3 0.25 0.1 1
        run 10 16
        = 1 065d868c 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 1 b51212a9 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        ev 0
        ev 1
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 0 6ae676ed 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 10 16
        = 0 6ae676ed 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        ev 24
        set gate 77
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e map,13.4d.0 -
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        ev 9
        ev 11
        ev 18
        set land 78
        set dock 79
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e 8.4e.0 -
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e map,7.4f.0 -
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e 1b.9.0 -
        ev 9
        ev 11
        ev 25
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - 83
        run 1 16
        = 0 342d33d7 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e map 6b
        run 1 16
        = 1 f6eef4da 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        run 1 16
        = 1 f6eef4da 44437fa9 c4fa0000 43b1d53c 3eec192c beec192b bf093b2e 3f093b2e - -
        """;
}
