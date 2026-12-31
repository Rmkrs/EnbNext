namespace EnbNext.Net7.Tests;

/// <summary>What retail's own listing does; <see cref="EnbCameraTestWorld"/> replays it.</summary>
internal static class EnbCameraTraceBTests
{
    internal const string Trace = """
        # into the dock
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        set seed 5
        set dock 20
        ev 10
        run 10 16
        = 6 1e770a60 45854fef 44bb8c5a c34a31d1 be315de7 3ef3e18a 3f4f652b be96d4f2 - -
        run 10 16
        = 6 cec88dbd 45854fef 44bb8c5a c34a31d1 be2a3e36 3ef494e3 3f509162 be912ce8 - -
        run 10 16
        = 6 3680bc56 45854fef 44bb8c5a c34a31d1 be21cca7 3ef570ba 3f51e3a1 be8a5d04 - -
        run 10 16
        = 6 7a160f27 45854fef 44bb8c5a c34a31d1 be17a5c5 3ef68400 3f535fe9 be8207b2 - -
        run 10 16
        = 6 44545e34 45854fef 44bb8c5a c34a31d1 be0b3d0b 3ef7e594 3f5507af be6f4f1a - -
        run 10 16
        = 6 06998f27 45854fef 44bb8c5a c34a31d1 bdf78d9d 3ef9b978 3f56d544 be54f713 - -
        run 10 16
        = 6 dcb42de7 45854fef 44bb8c5a c34a31d1 bdd028b0 3efc3a87 3f58b11d be32d4c8 - -
        run 10 16
        = 6 5a16ee44 45854fef 44bb8c5a c34a31d1 bd9cb231 3effcb03 3f5a598a be05c23b - -
        run 10 16
        = 6 75ecfd45 45854fef 44bb8c5a c34a31d1 bd2f408f 3f028689 3f5b2ea0 bd9324e9 - -
        run 10 16
        = 0 3843b9bd 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 map,7.14.0 -
        run 10 16
        = 0 621221ba 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 - -
        ev 22
        run 10 16
        = 1 d3c6e830 4463d20c c4f5bd8c 43fcab50 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 9296307a 4464a849 c4f5cf66 43fccf05 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # into the dock, other chance
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        set seed 8
        set dock 20
        ev 10
        run 10 33
        = 6 276edf5f 458104e0 44a0ca96 c34a0e49 3ea0f7ed becb40bf bf2d0d89 3f090d1d - -
        run 10 33
        = 6 890ea3f6 458104e0 44a0ca96 c34a0e49 3ea81542 bec42f18 bf27d828 3f0fcd84 - -
        run 10 33
        = 6 e7b16d36 458104e0 44a0ca96 c34a0e49 3eb32702 beb9aad4 bf1f1f49 3f1989ea - -
        run 10 33
        = 6 cd588fff 458104e0 44a0ca96 c34a0e49 3ec63d4c bea8cce0 bf0ee79f 3f27d3e2 - -
        run 10 33
        = 0 550ae989 458104e0 44a0ca96 c34a0e49 3edd3dce be960819 bef51638 3f34b4d6 map,7.14.0 -
        run 10 33
        = 0 bbd64b07 458104e0 44a0ca96 c34a0e49 3edd3dce be960819 bef51638 3f34b4d6 - -
        ev 11
        run 2 16
        = 0 f46d04c9 458104e0 44a0ca96 c34a0e49 3edd3dce be960819 bef51638 3f34b4d6 map 6b
        # out of the dock
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        set seed 6
        set dock 20
        ev 12
        run 10 16
        = 6 ed830bf7 4595cce6 44913138 c4001870 3f31c7f5 3eeef2fb 3e9c6668 3ee8ba21 - -
        run 10 16
        = 6 a9f424c0 4595cce6 44913138 c4001870 3f310745 3ef0706d 3e9de1a7 3ee87cb1 - -
        run 10 16
        = 6 18434778 4595cce6 44913138 c4001870 3f302f9c 3ef21407 3e9f8879 3ee837df - -
        run 10 16
        = 6 50de58ed 4595cce6 44913138 c4001870 3f2f3cb5 3ef3e394 3ea162bb 3ee7ea42 - -
        run 10 16
        = 6 2fe4d7b1 4595cce6 44913138 c4001870 3f2e2936 3ef5e606 3ea37a3e 3ee79201 - -
        run 10 16
        = 6 4e83dc41 4595cce6 44913138 c4001870 3f2cee4b 3ef823c1 3ea5db6f 3ee72cc1 - -
        run 10 16
        = 6 cf56ecb0 4595cce6 44913138 c4001870 3f2b8329 3efaa6f6 3ea89648 3ee6b754 - -
        run 10 16
        = 6 26dddb28 4595cce6 44913138 c4001870 3f29dc4b 3efd7c0e 3eabbf8a 3ee62d79 - -
        run 10 16
        = 6 58a6a222 4595cce6 44913138 c4001870 3f27ea61 3f005908 3eaf72b5 3ee58940 - -
        run 10 16
        = 1 86a70136 445a3cd6 c4f4f11e 43fb1270 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 b364b038 445acbc0 c4f4fd05 43fb2a44 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 97ffb742 445be5be c4f51485 43fb5942 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # a part of the dock
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        part 20 door 3900 1300 -100 0.5 -0.5 0.5 0.5
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        ini DOCK_A SubObject door
        set seed 5
        set dock 20
        ev 10
        run 10 16
        = 6 5d0472dd 45717b58 44930e02 4138d740 3f7d2cec bd38a65d bbd28ebd 3e105952 - -
        run 10 16
        = 6 1c875091 45717b58 44930e02 4138d740 3f7ca899 bd4d4f54 bbfe5d8a 3e1c837f - -
        run 10 16
        = 6 39c3444f 45717b58 44930e02 4138d740 3f7c0000 bd61f03a bc19491d 3e2af784 - -
        run 10 16
        = 6 0ee66c32 45717b58 44930e02 4138d740 3f7b2473 bd766ed6 bc38d907 3e3c6157 - -
        run 10 16
        = 6 31d3912b 45717b58 44930e02 4138d740 3f79fee0 bd85536a bc5faa5d 3e51b1cb - -
        run 10 16
        = 6 447c9d78 45717b58 44930e02 4138d740 3f7869d0 bd8f2c00 bc8829a0 3e6c406c - -
        run 10 16
        = 6 fe787b44 45717b58 44930e02 4138d740 3f76260d bd988a84 bca750fa 3e86fed2 - -
        run 10 16
        = 6 b9ae29e6 45717b58 44930e02 4138d740 3f72c546 bda10f35 bcd01f10 3e9cdab7 - -
        run 10 16
        = 6 e0e54165 45717b58 44930e02 4138d740 3f6d82d4 bda8077b bd0355f6 3eb9a4fd - -
        run 10 16
        = 0 2a91f31e 45717b58 44930e02 4138d740 3f69c8f4 bdaa9211 bd146177 3ecb5f14 map,7.14.0 -
        run 10 16
        = 0 46052942 45717b58 44930e02 4138d740 3f69c8f4 bdaa9211 bd146177 3ecb5f14 - -
        # no such part of the dock
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        part 20 door 3900 1300 -100 0.5 -0.5 0.5 0.5
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        ini DOCK_A SubObject window
        set seed 5
        set dock 20
        ev 10
        run 10 16
        = 6 1e770a60 45854fef 44bb8c5a c34a31d1 be315de7 3ef3e18a 3f4f652b be96d4f2 - -
        run 10 16
        = 6 cec88dbd 45854fef 44bb8c5a c34a31d1 be2a3e36 3ef494e3 3f509162 be912ce8 - -
        run 10 16
        = 6 3680bc56 45854fef 44bb8c5a c34a31d1 be21cca7 3ef570ba 3f51e3a1 be8a5d04 - -
        run 10 16
        = 6 7a160f27 45854fef 44bb8c5a c34a31d1 be17a5c5 3ef68400 3f535fe9 be8207b2 - -
        run 10 16
        = 6 44545e34 45854fef 44bb8c5a c34a31d1 be0b3d0b 3ef7e594 3f5507af be6f4f1a - -
        run 10 16
        = 6 06998f27 45854fef 44bb8c5a c34a31d1 bdf78d9d 3ef9b978 3f56d544 be54f713 - -
        run 10 16
        = 6 dcb42de7 45854fef 44bb8c5a c34a31d1 bdd028b0 3efc3a87 3f58b11d be32d4c8 - -
        run 10 16
        = 6 5a16ee44 45854fef 44bb8c5a c34a31d1 bd9cb231 3effcb03 3f5a598a be05c23b - -
        run 10 16
        = 6 75ecfd45 45854fef 44bb8c5a c34a31d1 bd2f408f 3f028689 3f5b2ea0 bd9324e9 - -
        run 10 16
        = 0 3843b9bd 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 map,7.14.0 -
        run 10 16
        = 0 621221ba 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 - -
        # it leans
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        bank 9 0.6
        obj 30 11 400 0 0 0
        fixed 30 3000 -2500 250 0 0.6 0 0.8 0 0 0
        set seed 3
        set gate 30
        ev 6
        run 5 16
        = 3 1aa0f881 449dc22f c4f3cad4 439e4757 bc214a4a 3f2459f1 3f443cd9 bc409529 - -
        run 5 16
        = 3 04136d37 449dc22f c4f3cad4 439e4757 bea8eed0 3f17e7c2 3f244413 beb6add1 - -
        run 5 16
        = 3 6c3b8e2e 449dc22f c4f3cad4 439e4757 bec0c71a 3f135030 3f1b86ad becb8676 - -
        run 5 16
        = 3 f7c95c06 449dc22f c4f3cad4 439e4757 bec97fb1 3f116684 3f181b01 bed2ca6e - -
        run 5 16
        = 3 2d1cfdb8 449dc22f c4f3cad4 439e4757 becdfceb 3f105d15 3f164c59 bed674b4 - -
        run 5 16
        = 3 e24f70a7 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        ev 22
        run 5 16
        = 1 e3dc140a 452c0295 c51c6bbd 43a18c2d 3ecb7127 bf01463e bf1a2de8 3ef288b9 map,13.1e.0 -
        bank 9 0.6
        set seed 5
        ev 23
        run 10 17
        = 11 04dc9d95 4533ef8a c51f6b11 43a0ac10 3edf64af bed2f0ba bf046e6e 3f1c32b1 - -
        run 10 17
        = 11 58019936 45386750 c5211b9e 43a02dbb 3ee8b030 beac855d bee44594 3f3192af - -
        run 10 17
        = 11 79006e44 453b3e26 c5222e7f 439fdd73 3eecbe0c be8f61bc bec7e76c 3f3ec5d7 - -
        run 10 17
        = 11 da2ff764 453d2f2c c522ea77 439fa68e 3eee53e5 be73deaa beb2c73b 3f4711b1 - -
        run 10 17
        = 11 195d09c1 453e9421 c5237177 439f7f1f 3eeece85 be54c830 bea363c0 3f4c63b2 - -
        run 10 17
        = 11 4d5c3678 453f9d92 c523d5d9 439f61ce 3eeed3d7 be3e6e48 be985449 3f4fde06 - -
        ev 22
        run 2 17
        = 1 84fc4d23 45e9cfed c55c2d4b 4349995e 3ee9d2e2 3ef4ccd4 3f0bdf05 3f039cd7 - -
        bank 9 -0.4
        ev 20
        run 10 17
        = 10 2442d10d 45ea4bf5 c55bef57 434e68ae 3ead4669 3f083a24 3f2cfff3 3ec360e7 - -
        run 10 17
        = 10 6a6f8670 45eaab08 c55bbfdb 4352187d 3e11ccb5 3f1d4177 3f42a62e 3e1f7d82 - -
        run 10 17
        = 10 eb50b634 45eaf540 c55b9ac7 4354f950 bca2ddbb 3f23ff9e 3f446d31 bcb2ed1c - -
        run 10 17
        = 10 2eb7f96e 45eb3007 c55b7d6a 435740ce be0e5636 3f23507b 3f3e18d8 be18e8c7 - -
        run 10 17
        = 10 ba2dae18 45eb5f19 c55b65e8 43591418 be646fb8 3f1fe002 3f35acdb be739892 - -
        run 10 17
        = 10 5b5ca84b 45eb8522 c55b52e9 435a8db3 be904384 3f1beb9b 3f2db192 be990075 - -
        # a dock without a bone
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        pic 20 dock_b 0 0 0 0 0 0 1
        ini DOCK_B SX 300
        ini DOCK_B SY 200
        ini DOCK_B SZ 100
        ini DOCK_B Duration 9
        set dock 20
        ev 10
        run 1 16
        = 6 b0ccc21e 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 1 16
        = 0 88f22de4 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,7.14.0 -
        run 5 16
        = 0 714e2d50 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # a dock without a picture
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        set dock 20
        ev 10
        run 1 16
        = 6 f108518e 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 3 16
        = 0 ae767fb5 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,7.14.0 -
        set dock 20
        ev 12
        run 1 16
        = 6 b04a9b57 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 3 16
        = 1 fb3aa293 443c3214 c4f27039 43f610a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # no dock, no option, attacked
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set dock 21
        ev 10
        run 1 16
        = 6 f108518e 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - 82
        run 3 16
        = 0 ae767fb5 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,7.15.0 -
        ev 22
        run 2 16
        = 1 f2e8f833 443bcefe c4f267f7 43f60021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        set opt 7
        set dock 20
        ev 10
        run 3 16
        = 0 06788dff 443bcefe c4f267f7 43f60021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,7.14.0 -
        set dock 20
        ev 12
        run 2 16
        = 1 b18b8eba 443e0d72 c4f297d6 43f65fdf beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 2 16
        = 1 d74efe54 443e1214 c4f29839 43f660a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set opt 255
        set attacked 1 20
        set dock 20
        ev 10
        run 3 16
        = 0 b07a42fe 443e1214 c4f29839 43f660a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,7.14.0 -
        # the gate is near
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 11 400 0 0 0
        fixed 30 3000 -2500 250 0 0.6 0 0.8 0 0 0
        set seed 3
        set gate 30
        ev 6
        run 5 16
        = 3 1aa0f881 449dc22f c4f3cad4 439e4757 bc214a4a 3f2459f1 3f443cd9 bc409529 - -
        run 5 16
        = 3 04136d37 449dc22f c4f3cad4 439e4757 bea8eed0 3f17e7c2 3f244413 beb6add1 - -
        run 5 16
        = 3 6c3b8e2e 449dc22f c4f3cad4 439e4757 bec0c71a 3f135030 3f1b86ad becb8676 - -
        run 5 16
        = 3 f7c95c06 449dc22f c4f3cad4 439e4757 bec97fb1 3f116684 3f181b01 bed2ca6e - -
        run 5 16
        = 3 2d1cfdb8 449dc22f c4f3cad4 439e4757 becdfceb 3f105d15 3f164c59 bed674b4 - -
        run 5 16
        = 3 e24f70a7 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 c9a84abe 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e map,13.1e.0 -
        run 5 16
        = 0 5f2dde00 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 ebd41008 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 3347b768 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 8294ea25 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 44c5567a 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 015f2756 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 9ec82db8 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        run 5 16
        = 0 ce1ab228 449dc22f c4f3cad4 439e4757 bed0b829 3f0fb6fe 3f152ee1 bed8a93e - -
        ev 22
        run 10 16
        = 1 f6e86f4d 45beb5ed c54690fe 436d52bf 3ee9d2e3 3ef4ccd3 3f0bdf04 3f039cd6 - -
        run 10 16
        = 1 67a058fb 45cab422 c54c945a 4363620d 3ee9d2e3 3ef4ccd3 3f0bdf04 3f039cd6 - -
        # the gate is far
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 11 400 0 0 0
        fixed 30 60000 -2500 250 0 0.6 0 0.8 0 0 0
        set seed 77
        set gate 30
        ev 6
        run 10 33
        = 3 3b4aa59e 449b4cc8 c4ecd30a 438aed5e bef272c2 3f0951b2 3f06129e beecb769 - -
        run 10 33
        = 3 ed8bcbad 449b4cc8 c4ecd30a 438aed5e bef9b9bd 3f04437c 3f02fe22 bef75374 - -
        run 10 33
        = 3 0dea8188 449b4cc8 c4ecd30a 438aed5e befb9c8d 3f02e2ce 3f0220db befa27b7 - -
        run 10 33
        = 3 e028fc90 449b4cc8 c4ecd30a 438aed5e befc7a14 3f023e71 3f01b8c9 befb76fc - -
        run 10 33
        = 3 5a8d9f2e 449b4cc8 c4ecd30a 438aed5e befcf93a 3f01df5e 3f017c50 befc3844 - -
        run 10 33
        = 3 bc49b4ab 449b4cc8 c4ecd30a 438aed5e befd4bb4 3f01a167 3f0154c9 befcb5fe - -
        run 10 33
        = 3 29267bb5 449b4cc8 c4ecd30a 438aed5e befd8587 3f0175d0 3f0138ee befd0e50 - -
        run 10 33
        = 3 20e8022d 449b4cc8 c4ecd30a 438aed5e befdb054 3f01557b 3f01243f befd4fc3 - -
        run 10 33
        = 3 94c94ab9 449b4cc8 c4ecd30a 438aed5e befdd148 3f013c8c 3f011447 befd8232 - -
        run 10 33
        = 3 3f941cf1 449b4cc8 c4ecd30a 438aed5e befdeb6e 3f0128bb 3f010792 befdaa41 - -
        run 10 33
        = 3 0c96286a 449b4cc8 c4ecd30a 438aed5e befe00b3 3f01189b 3f00fd3a befdcad8 - -
        run 10 33
        = 3 0598a8b1 449b4cc8 c4ecd30a 438aed5e befe1251 3f010b3a 3f00f4a3 befde5dc - -
        run 10 33
        = 3 21535273 449b4cc8 c4ecd30a 438aed5e befe212a 3f00fff2 3f00ed67 befdfca3 - -
        run 10 33
        = 3 422227f7 449b4cc8 c4ecd30a 438aed5e befe2dd7 3f00f64f 3f00e735 befe1017 - -
        run 10 33
        = 3 80acea28 449b4cc8 c4ecd30a 438aed5e befe38cb 3f00edfa 3f00e1db befe20e9 - -
        run 10 33
        = 3 0f321d88 449b4cc8 c4ecd30a 438aed5e befe425b 3f00e6b4 3f00dd2f befe2f94 - -
        run 10 33
        = 3 bbcd4177 449b4cc8 c4ecd30a 438aed5e befe4ac6 3f00e04c 3f00d912 befe3c82 - -
        run 10 33
        = 3 17a81f30 449b4cc8 c4ecd30a 438aed5e befe523a 3f00da9e 3f00d56b befe47fa - -
        run 10 33
        = 3 2af8416c 449b4cc8 c4ecd30a 438aed5e befe58e2 3f00d58b 3f00d227 befe5236 - -
        run 10 33
        = 3 359c7fd1 449b4cc8 c4ecd30a 438aed5e befe5edf 3f00d0fb 3f00cf38 befe5b65 - -
        run 10 33
        = 3 7d6ab498 449b4cc8 c4ecd30a 438aed5e befe6448 3f00ccdc 3f00cc92 befe63b9 - -
        run 10 33
        = 0 4fa20b7e 449b4cc8 c4ecd30a 438aed5e befe664d 3f00cb52 3f00cb94 befe66d0 map,13.1e.0 -
        run 10 33
        = 0 25499ae6 449b4cc8 c4ecd30a 438aed5e befe664d 3f00cb52 3f00cb94 befe66d0 - -
        run 10 33
        = 0 e1eed509 449b4cc8 c4ecd30a 438aed5e befe664d 3f00cb52 3f00cb94 befe66d0 - -
        run 10 33
        = 0 f5324823 449b4cc8 c4ecd30a 438aed5e befe664d 3f00cb52 3f00cb94 befe66d0 - -
        run 10 33
        = 0 f1f87eae 449b4cc8 c4ecd30a 438aed5e befe664d 3f00cb52 3f00cb94 befe66d0 - -
        # gates on every side
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 11 400 0 0 0
        fixed 30 3000 -2500 250 0 0.6 0 0.8 0 0 0
        ev 22
        run 2 16
        = 1 976b1b07 44374449 c4f20713 43f53e58 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 1
        set gate 30
        ev 6
        run 10 33
        = 3 7b5f9044 449e01ea c4f3d335 43899604 becd6842 3f14bd47 3f152da7 bece0374 - -
        run 10 33
        = 0 e412752e 449e01ea c4f3d335 43899604 bed362b1 3f119d80 3f135f94 bed5f00e map,13.1e.0 -
        run 10 33
        = 0 cbd3f181 449e01ea c4f3d335 43899604 bed362b1 3f119d80 3f135f94 bed5f00e - -
        run 10 33
        = 0 0cf33122 449e01ea c4f3d335 43899604 bed362b1 3f119d80 3f135f94 bed5f00e - -
        run 10 33
        = 0 55724331 449e01ea c4f3d335 43899604 bed362b1 3f119d80 3f135f94 bed5f00e - -
        ev 22
        run 2 16
        = 1 21045151 45f03267 c55f6a46 4343893f 3ee9dd7e 3ef4cd12 3f0bdb4b 3f039bf9 - -
        set seed 2
        set gate 30
        ev 6
        run 10 33
        = 3 9f9213e6 45e415b8 c566c307 431e0f0f 3f154a5a 3ece2b31 3ecd4086 3f14a06c - -
        run 10 33
        = 3 0b26d2d9 45e415b8 c566c307 431e0f0f 3f129ec4 3ed95a22 3ed5ccae 3f103946 - -
        run 10 33
        = 3 9b919197 45e415b8 c566c307 431e0f0f 3f11dd35 3edc56b9 3ed80a15 3f0f0495 - -
        run 10 33
        = 0 4d9d0d59 45e415b8 c566c307 431e0f0f 3f11a89f 3edd233c 3ed8a2ae 3f0eb176 map,13.1e.0 -
        run 10 33
        = 0 56096f77 45e415b8 c566c307 431e0f0f 3f11a89f 3edd233c 3ed8a2ae 3f0eb176 - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 3
        set gate 30
        ev 6
        run 10 33
        = 3 42b8bad4 449e227e c4f3dbcd 439e62b7 bec8ee40 3f1183ee 3f185611 bed2595a - -
        run 10 33
        = 0 c56ba14a 449e227e c4f3dbcd 439e62b7 bed0a132 3f0fb8f1 3f153945 bed89d8d map,13.1e.0 -
        run 10 33
        = 0 a3bdf04f 449e227e c4f3dbcd 439e62b7 bed0a132 3f0fb8f1 3f153945 bed89d8d - -
        run 10 33
        = 0 7a25cfb6 449e227e c4f3dbcd 439e62b7 bed0a132 3f0fb8f1 3f153945 bed89d8d - -
        run 10 33
        = 0 70b108c2 449e227e c4f3dbcd 439e62b7 bed0a132 3f0fb8f1 3f153945 bed89d8d - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 4
        set gate 30
        ev 6
        run 10 33
        = 3 ab94ede5 45e415c3 c566c2dc 431e205d 3f1548dc 3ece29df 3ecd42d9 3f14a193 - -
        run 10 33
        = 3 7bf7bb17 45e415c3 c566c2dc 431e205d 3f129e25 3ed95986 3ed5cdb1 3f1039c1 - -
        run 10 33
        = 3 23500f0f 45e415c3 c566c2dc 431e205d 3f11dcd2 3edc5657 3ed80abc 3f0f04e3 - -
        run 10 33
        = 0 af3812a2 45e415c3 c566c2dc 431e205d 3f11a84c 3edd22e7 3ed8a33c 3f0eb1b8 map,13.1e.0 -
        run 10 33
        = 0 9189be37 45e415c3 c566c2dc 431e205d 3f11a84c 3edd22e7 3ed8a33c 3f0eb1b8 - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 5
        set gate 30
        ev 6
        run 10 33
        = 3 e0d6b256 449e2272 c4f3dc36 439e6b53 bec8ecde 3f118269 3f18572f bed25ba4 - -
        run 10 33
        = 0 a9bfd662 449e2272 c4f3dc36 439e6b53 bed0a057 3f0fb80c 3f1539ec bed89ef1 map,13.1e.0 -
        run 10 33
        = 0 6fbdb51f 449e2272 c4f3dc36 439e6b53 bed0a057 3f0fb80c 3f1539ec bed89ef1 - -
        run 10 33
        = 0 f35a0e7a 449e2272 c4f3dc36 439e6b53 bed0a057 3f0fb80c 3f1539ec bed89ef1 - -
        run 10 33
        = 0 37bc1c6e 449e2272 c4f3dc36 439e6b53 bed0a057 3f0fb80c 3f1539ec bed89ef1 - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 6
        set gate 30
        ev 6
        run 10 33
        = 3 98f05884 45e415cd c566c2ac 431e3196 3f15475f 3ece288e 3ecd452e 3f14a2ba - -
        run 10 33
        = 3 fe64ab3f 45e415cd c566c2ac 431e3196 3f129d86 3ed958ee 3ed5ceb9 3f103a3b - -
        run 10 33
        = 3 3328f116 45e415cd c566c2ac 431e3196 3f11dc6d 3edc55f2 3ed80b63 3f0f0530 - -
        run 10 33
        = 0 4598a93a 45e415cd c566c2ac 431e3196 3f11a7f8 3edd2294 3ed8a3c9 3f0eb1f8 map,13.1e.0 -
        run 10 33
        = 0 2574974f 45e415cd c566c2ac 431e3196 3f11a7f8 3edd2294 3ed8a3c9 3f0eb1f8 - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 7
        set gate 30
        ev 6
        run 10 33
        = 3 2324f15c 449e2266 c4f3dc9e 439e73ef bec8eb7a 3f1180e5 3f18584e bed25deb - -
        run 10 33
        = 0 95bc0b3c 449e2266 c4f3dc9e 439e73ef bed09f7b 3f0fb729 3f153a93 bed8a05a map,13.1e.0 -
        run 10 33
        = 0 d70c9797 449e2266 c4f3dc9e 439e73ef bed09f7b 3f0fb729 3f153a93 bed8a05a - -
        run 10 33
        = 0 1dbb3dba 449e2266 c4f3dc9e 439e73ef bed09f7b 3f0fb729 3f153a93 bed8a05a - -
        run 10 33
        = 0 dd042102 449e2266 c4f3dc9e 439e73ef bed09f7b 3f0fb729 3f153a93 bed8a05a - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 8
        set gate 30
        ev 6
        run 10 33
        = 3 095b1b60 45e5bbcf c55957ee 42e88412 3f0b7970 3ef3e6a8 3ee8930a 3f04ff4b - -
        run 10 33
        = 3 f3e770a9 45e5bbcf c55957ee 42e88412 3f0e755e 3ee95850 3ee15efa 3f09971f - -
        run 10 33
        = 3 8af20439 45e5bbcf c55957ee 42e88412 3f0f3981 3ee67ab1 3edf6036 3f0acf78 - -
        run 10 33
        = 0 c2b96566 45e5bbcf c55957ee 42e88412 3f0f6d6a 3ee5b599 3eded63b 3f0b22e5 map,13.1e.0 -
        run 10 33
        = 0 add4973f 45e5bbcf c55957ee 42e88412 3f0f6d6a 3ee5b599 3eded63b 3f0b22e5 - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 9
        set gate 30
        ev 6
        run 10 33
        = 3 42f48b53 449e0156 c4f3d4c0 4389738d becd7194 3f14c1df 3f1527ad becdfe31 - -
        run 10 33
        = 0 5d05e0d1 449e0156 c4f3d4c0 4389738d bed36869 3f11a031 3f135c10 bed5ecc9 map,13.1e.0 -
        run 10 33
        = 0 070f15b7 449e0156 c4f3d4c0 4389738d bed36869 3f11a031 3f135c10 bed5ecc9 - -
        run 10 33
        = 0 2e5a7a46 449e0156 c4f3d4c0 4389738d bed36869 3f11a031 3f135c10 bed5ecc9 - -
        run 10 33
        = 0 0c8e4012 449e0156 c4f3d4c0 4389738d bed36869 3f11a031 3f135c10 bed5ecc9 - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 11
        set gate 30
        ev 6
        run 10 33
        = 3 b96f675f 45e5c408 c5595c5f 431e5ca0 3f0890a5 3eeec778 3eedca85 3f07fff9 - -
        run 10 33
        = 3 f55dbac7 45e5c408 c5595c5f 431e5ca0 3f0d2ff5 3ee74177 3ee38176 3f0ae5db - -
        run 10 33
        = 3 05280d05 45e5c408 c5595c5f 431e5ca0 3f0e6996 3ee52b42 3ee0b74a 3f0ba52d - -
        run 10 33
        = 0 69e8d606 45e5c408 c5595c5f 431e5ca0 3f0ebd4b 3ee49ae2 3edff771 3f0bd7df map,13.1e.0 -
        run 10 33
        = 0 ef7e41e3 45e5c408 c5595c5f 431e5ca0 3f0ebd4b 3ee49ae2 3edff771 3f0bd7df - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 12
        set gate 30
        ev 6
        run 10 33
        = 3 a24b60ee 449748ac c5075048 438966a3 beedfa64 3f081bbd 3f08754e beee96ff - -
        run 10 33
        = 0 0f80ef70 449748ac c5075048 438966a3 bee6b17f 3f0a1ed9 3f0bc1b6 bee96d15 map,13.1e.0 -
        run 10 33
        = 0 400cc13b 449748ac c5075048 438966a3 bee6b17f 3f0a1ed9 3f0bc1b6 bee96d15 - -
        run 10 33
        = 0 8a02807e 449748ac c5075048 438966a3 bee6b17f 3f0a1ed9 3f0bc1b6 bee96d15 - -
        run 10 33
        = 0 d4cf3ef6 449748ac c5075048 438966a3 bee6b17f 3f0a1ed9 3f0bc1b6 bee96d15 - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 16
        set gate 30
        ev 6
        run 10 33
        = 3 eb2d8fe8 45e415fe c566c1b5 431e87aa 3f153fe6 3ece2200 3ecd50d9 3f14a877 - -
        run 10 33
        = 3 50ab0d77 45e415fe c566c1b5 431e87aa 3f129a6c 3ed955f7 3ed5d3da 3f103c9a - -
        run 10 33
        = 3 c9c28716 45e415fe c566c1b5 431e87aa 3f11da78 3edc5408 3ed80ead 3f0f06ae - -
        run 10 33
        = 0 db7b8f51 45e415fe c566c1b5 431e87aa 3f11a650 3edd20f2 3ed8a690 3f0eb33b map,13.1e.0 -
        run 10 33
        = 0 440edd3f 45e415fe c566c1b5 431e87aa 3f11a650 3edd20f2 3ed8a690 3f0eb33b - -
        ev 22
        run 2 16
        = 1 9b7e3e06 445bf0a5 c5014fa8 43b9dc21 3eeffd63 bee15082 bf074979 3f0ded0e - -
        set seed 17
        set gate 30
        ev 6
        run 10 33
        = 3 1b2057b6 449e2229 c4f3deaf 439e9ef9 bec8e48f 3f11794e 3f185de2 bed2695d - -
        run 10 33
        = 0 e7622747 449e2229 c4f3deaf 439e9ef9 bed09b32 3f0fb2b0 3f153dd5 bed8a75d map,13.1e.0 -
        run 10 33
        = 0 543f5b6b 449e2229 c4f3deaf 439e9ef9 bed09b32 3f0fb2b0 3f153dd5 bed8a75d - -
        run 10 33
        = 0 5bf000d6 449e2229 c4f3deaf 439e9ef9 bed09b32 3f0fb2b0 3f153dd5 bed8a75d - -
        run 10 33
        = 0 0b22b062 449e2229 c4f3deaf 439e9ef9 bed09b32 3f0fb2b0 3f153dd5 bed8a75d - -
        ev 22
        run 2 16
        = 1 608e83d1 45f0326a c55f6a4c 43438954 3ee9dd7e 3ef4cd10 3f0bdb4b 3f039bf9 - -
        set seed 19
        set gate 30
        ev 6
        run 10 33
        = 3 845ac3a1 45e5c3fb c5595d34 431ea17a 3f088ca5 3eeebd27 3eedd11a 3f0805a3 - -
        run 10 33
        = 3 58acaeee 45e5c3fb c5595d34 431ea17a 3f0d2e36 3ee73d35 3ee38420 3f0ae850 - -
        run 10 33
        = 3 c1d1457d 45e5c3fb c5595d34 431ea17a 3f0e6876 3ee52896 3ee0b8f5 3f0ba6be - -
        run 10 33
        = 0 f8f9d680 45e5c3fb c5595d34 431ea17a 3f0ebc58 3ee498a2 3edff8db 3f0bd932 map,13.1e.0 -
        run 10 33
        = 0 ae002a63 45e5c3fb c5595d34 431ea17a 3f0ebc58 3ee498a2 3edff8db 3f0bd932 - -
        # a dock with crooked numbers
        ini ODD_2 SX 377.1
        ini ODD_2 SY 140.7
        ini ODD_2 SZ -91.1
        ini ODD_2 Bone bay
        ini ODD_2 Duration 0.4
        ini ODD_1 SX -421.3
        ini ODD_1 SY 140.7
        ini ODD_1 SZ 72.9
        ini ODD_1 Bone bay
        ini ODD_1 Duration 0.4
        ini ODD_0 SX 613.7
        ini ODD_0 SY 217.3
        ini ODD_0 SZ 72.9
        ini ODD_0 Bone bay
        ini ODD_0 Duration 0.4
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 3 1 -2 0 0 0 1 0 0 0
        pic 20 Odd_0 3.1 1.4 -1.8 0.1 0.2 -0.3 0.92736185
        set seed 5
        set dock 20
        ev 10
        run 10 16
        = 6 ec9a1f92 c38ab7b0 433a72d6 4306d356 bea741ad 3ef7163d 3f2c472c bee93c1f - -
        run 10 16
        = 6 527b3b10 c38ab7b0 433a72d6 4306d356 bea5e4f1 3ef74d4c 3f2cf055 bee8053e - -
        run 10 16
        = 0 cf4fe91b c38ab7b0 433a72d6 4306d356 bea4d1aa 3ef7785b 3f2d7578 bee70d7a map,7.14.0 -
        run 10 16
        = 0 5378ad0f c38ab7b0 433a72d6 4306d356 bea4d1aa 3ef7785b 3f2d7578 bee70d7a - -
        ev 22
        run 3 16
        = 1 73195c04 44495214 c4f38839 43f840a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 20 Odd_1 3.1 1.4 -1.8 0.1 0.2 -0.3 0.92736185
        set seed 6
        set dock 20
        ev 10
        run 10 16
        = 6 ae96077e 43b0f0ca c3a8109c c38c975e 3f518729 3e9e0fd4 3e2f1d81 3ee82254 - -
        run 10 16
        = 6 83a1a291 43b0f0ca c3a8109c c38c975e 3f50f168 3e9fd93a 3e31de1c 3ee87f0d - -
        run 10 16
        = 0 8992f066 43b0f0ca c3a8109c c38c975e 3f507a35 3ea13f22 3e340bcf 3ee8c88f map,7.14.0 -
        run 10 16
        = 0 5de47362 43b0f0ca c3a8109c c38c975e 3f507a35 3ea13f22 3e340bcf 3ee8c88f - -
        ev 22
        run 3 16
        = 1 7b0241ef 44597214 c4f4e039 43faf0a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 20 Odd_2 3.1 1.4 -1.8 0.1 0.2 -0.3 0.92736185
        set seed 7
        set dock 20
        ev 10
        run 10 16
        = 6 ec7770b1 c3d898cb 43325026 43b7763e 3e87f579 beb7bf91 bf38250b 3f08408f - -
        run 10 16
        = 6 915e0d0a c3d898cb 43325026 43b7763e 3e86b32a beb7fb5d bf38f13b 3f07672f - -
        run 10 16
        = 0 8c7230e5 c3d898cb 43325026 43b7763e 3e85b548 beb82b33 bf3991d8 3f06b9a9 map,7.14.0 -
        run 10 16
        = 0 a0c13ccb c3d898cb 43325026 43b7763e 3e85b548 beb82b33 bf3991d8 3f06b9a9 - -
        ev 22
        run 3 16
        = 1 a48f0323 44699214 c4f63839 43fda0a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # near a thing that is no gate
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 2 400 0 0 0
        fixed 30 1120 -2000 300 0 0 0 1 0 0 0
        set gate 30
        ev 6
        run 5 16
        = 3 993bf853 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 79b25bf8 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 833ef840 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 cd608a11 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 959f00fe 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 700
        = 3 9bbb934c 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 3 16
        = 0 6004e166 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,13.1e.0 -
        # after a dock none
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 20 2 500 0 0 0
        fixed 20 4000 1500 -200 0 0 0.6 0.8 0 0 0
        pic 20 Dock_a 4100 1450 -180 0.1 0.2 -0.3 0.92736185
        ini DOCK_A SX 600
        ini DOCK_A SY 20
        ini DOCK_A SZ -10
        ini DOCK_A EX 10
        ini DOCK_A EY 5
        ini DOCK_A EZ -3
        ini DOCK_A Angle 60
        ini DOCK_A Radius 1.75
        ini DOCK_A Bone bay
        ini DOCK_A Speed 0.25
        ini DOCK_A Duration 1.5
        ini DOCK_A EnterLead 500
        ini DOCK_A ExitLead 800
        set seed 5
        set dock 20
        ev 10
        run 10 16
        = 6 1e770a60 45854fef 44bb8c5a c34a31d1 be315de7 3ef3e18a 3f4f652b be96d4f2 - -
        run 10 16
        = 6 cec88dbd 45854fef 44bb8c5a c34a31d1 be2a3e36 3ef494e3 3f509162 be912ce8 - -
        run 10 16
        = 6 3680bc56 45854fef 44bb8c5a c34a31d1 be21cca7 3ef570ba 3f51e3a1 be8a5d04 - -
        run 10 16
        = 6 7a160f27 45854fef 44bb8c5a c34a31d1 be17a5c5 3ef68400 3f535fe9 be8207b2 - -
        run 10 16
        = 6 44545e34 45854fef 44bb8c5a c34a31d1 be0b3d0b 3ef7e594 3f5507af be6f4f1a - -
        run 10 16
        = 6 06998f27 45854fef 44bb8c5a c34a31d1 bdf78d9d 3ef9b978 3f56d544 be54f713 - -
        run 10 16
        = 6 dcb42de7 45854fef 44bb8c5a c34a31d1 bdd028b0 3efc3a87 3f58b11d be32d4c8 - -
        run 10 16
        = 6 5a16ee44 45854fef 44bb8c5a c34a31d1 bd9cb231 3effcb03 3f5a598a be05c23b - -
        run 10 16
        = 6 75ecfd45 45854fef 44bb8c5a c34a31d1 bd2f408f 3f028689 3f5b2ea0 bd9324e9 - -
        run 10 16
        = 0 3843b9bd 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 map,7.14.0 -
        run 10 16
        = 0 621221ba 45854fef 44bb8c5a c34a31d1 bcb00e74 3f044ccd 3f5ae7c7 bd11a717 - -
        ev 22
        run 5 16
        = 1 07edf89b 44639cd6 c4f5b91e 43fca270 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set dock 21
        ev 10
        run 1 16
        = 6 633a2623 45854fef 44bb8c5a c34a31d1 3e85b1c0 3f3299d9 3f1ff402 3e6f7875 - 82
        run 3 16
        = 0 da562881 45854fef 44bb8c5a c34a31d1 3e85b1c0 3f3299d9 3f1ff402 3e6f7875 map,7.15.0 -
        ev 22
        run 3 16
        = 1 d1ac7c3a 4466f214 c4f60039 43fd30a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set dock 21
        ev 12
        run 1 16
        = 6 48ceea7d 45854fef 44bb8c5a c34a31d1 3e855df5 3f32b0d8 3f1ffba5 3e6ecf07 - 82
        run 3 16
        = 1 6f521f2f 44687214 c4f62039 43fd70a5 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # no gate
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 30 2 400 0 0 0
        fixed 30 3000 -2500 250 0 0.6 0 0.8 0 0 0
        set gate 30
        ev 6
        run 5 16
        = 3 993bf853 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 79b25bf8 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 833ef840 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 cd608a11 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 5 16
        = 3 959f00fe 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set gate 31
        ev 24
        run 2 16
        = 0 63d58289 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf map,13.1f.0 -
        ev 22
        run 2 16
        = 1 ad14b9ee 44446efe c4f31ff7 43f77021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set gate 31
        ev 6
        run 10 33
        = 3 38296174 44446efe c4f31ff7 43f77021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 33
        = 3 dc18de6e 44446efe c4f31ff7 43f77021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 33
        = 3 d3168395 44446efe c4f31ff7 43f77021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        gone 9
        run 3 33
        = 3 6fd86a83 44446efe c4f31ff7 43f77021 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - 41,41,41
        # an emote near
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        chase 0.3 1.5 0.2 0.05 1
        run 10 17
        = 1 d46199d5 4444c673 c4f3971b 43e438bb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 e1b5f262 444ecd91 c4f4b7b4 43d90692 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 a3a3e84b 4456c09a c4f595f3 43d146dc beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 20
        run 10 17
        = 10 9ed1ec2d 4454299a c4f54b5b 43d42da5 beac0777 3ebb62b7 3f394903 bef52e8a - -
        run 10 17
        = 10 e201001a 4452223b c4f510ec 43d67382 beaafda1 3ec27ca7 3f350a7f befcf020 - -
        run 10 17
        = 10 967672e0 445085d5 c4f4e285 43d84187 beab3acc 3ec88b1f 3f318bd2 bf00f41e - -
        run 10 17
        = 10 6a2b9b78 444f3add c4f4bd48 43d9b455 beac50f2 3ecdcc45 3f2ea3ef bf027b28 - -
        run 10 17
        = 10 3b51854c 444e2ef2 c4f49f25 43dae07c beadf0f1 3ed26af4 3f2c3138 bf0359c7 - -
        run 10 17
        = 10 b0099c52 444d5493 c4f48694 43dbd523 beafe310 3ed685e3 3f2a1972 bf03c4e5 - -
        run 10 17
        = 10 d299d022 444ca193 c4f47270 43dc9dae beb200c5 3eda33ce 3f284897 bf03e140 - -
        run 10 17
        = 10 13b7ef51 444c0e2d c4f461db 43dd42d1 beb42ff0 3edd8611 3f26af9b bf03c870 - -
        ev 21
        run 10 17
        = 1 d3bb3cb3 4460ba2a c4f664db 43d3f482 beb300a4 3ed174a2 3f2dfd26 beff3ab2 - -
        run 10 17
        = 1 1d374953 446ede15 c4f7c196 43ce3360 beb1fc9e 3ec8b535 3f32fc09 bef913ae - -
        run 10 17
        = 1 a8852054 44797097 c4f8c342 43ca6ceb beb12e04 3ec26b11 3f366e47 bef49988 - -
        run 10 17
        = 1 85389b0d 4480ef08 c4f98e04 43c7df2e beb0908e 3ebdeb5f 3f38d2f3 bef15ef7 - -
        run 10 17
        = 1 caab2464 448475cf c4fa356d 43c62091 beb01b84 3ebab666 3f3a7e96 beef0e6a - -
        run 10 17
        = 1 29780e0e 44878694 c4fac4ff 43c4f249 beafc5e4 3eb86e84 3f3baa32 beed6753 - -
        # an emote far
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        chase 0.3 9 0.2 0.05 1
        run 10 17
        = 1 4492cc2c 44240524 c4efb0d1 44092f96 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 cbc7a909 44199bd2 c4ee630b 4411f050 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 a39edaaf 4413a20e c4ed9a32 4417c30f beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 85b51f41 44103b2a c4ed1e2a 441be969 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 83e1f298 440e76d0 c4ecd29e 441f0678 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 38ea83bd 440dd011 c4eca7cc 4421769c beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 dac981aa 440dfa3d c4ec9472 4423726e beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 17
        = 1 46038bc3 440ec911 c4ec931a 44251d59 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 21
        ev 20
        run 10 17
        = 1 21c27903 44100a2f c4ec9fe3 44266c56 beae7eda 3eb35ed8 3f3e1815 beea79ac - -
        run 10 17
        = 1 c03e4e18 4411dc96 c4ecb9c2 4427b1e1 beae9f22 3eb339b5 3f3e3340 beea25ce - -
        run 10 17
        = 1 03a95ab6 441410e3 c4ecde06 4428ce2e beaeb5f8 3eb31f69 3f3e4676 bee9ea74 - -
        run 10 17
        = 1 0b4cd73b 44169679 c4ed0af4 4429c793 beaec617 3eb30cc5 3f3e5408 bee9c06b - -
        run 10 17
        = 1 e1070bca 44195e82 c4ed3f04 442aa367 beaed17d 3eb2ff93 3f3e5d9f bee9a2aa - -
        run 10 17
        = 1 a31195d1 441c5c1f c4ed78e0 442b6657 beaed990 3eb2f63f 3f3e646b bee98d9e - -
        run 10 17
        = 1 533d00ad 441f8476 c4edb764 442c1473 beaedf45 3eb2efa3 3f3e6936 bee97eb7 - -
        run 10 17
        = 1 56557b49 4422ce97 c4edf9a4 442cb142 beaee355 3eb2eafd 3f3e6ca2 bee97434 - -
        ev 22
        run 10 17
        = 1 cc3dc54f 44263341 c4ee3eda 442d3fca beaee631 3eb2e7ae 3f3e6f0a bee96cbf - -
        run 10 17
        = 1 8bb4a574 4429aca4 c4ee8667 442dc292 beaee836 3eb2e557 3f3e70be bee96779 - -
        run 10 17
        = 1 12e11e1d 442d3627 c4eecfc9 442e3bbf beaee836 3eb2e557 3f3e70be bee96779 - -
        run 10 17
        = 1 4248d06c 4430cc29 c4ef1a9f 442ead14 beaee836 3eb2e557 3f3e70be bee96779 - -
        run 10 17
        = 1 2c67e4cb 44346bd5 c4ef6696 442f180a beaee836 3eb2e557 3f3e70be bee96779 - -
        run 10 17
        = 1 d40e2c96 443812f8 c4efb36c 442f7dd4 beaee836 3eb2e557 3f3e70be bee96779 - -
        # a rescue
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 5
        ev 23
        run 10 17
        = 11 930c3930 4458d9a8 c4f1322f 43d33cfb be21fe30 3f0235bd 3f4ea939 be821d7c - -
        run 10 17
        = 11 c3552ca7 446b5933 c4f0be9e 43c09474 bc8e322c 3f171d0f 3f4d2f4c bdc0b16c - -
        run 10 17
        = 11 e249f53a 4476ed4d c4f07649 43b4e6b3 3daa62b8 3f213430 3f45a40c 3cba01a6 - -
        run 10 17
        = 11 de22236e 447ec494 c4f0454c 43acfe0c 3e1cc67d 3f25d12f 3f3d26fe 3dd78bff - -
        run 10 17
        = 11 9bd2425e 44822e49 c4f02259 43a759a4 3e4e272e 3f27c7a9 3f35a136 3e26ded0 - -
        run 10 17
        = 11 db5dc0e7 44844026 c4f0087c 43a32cbe 3e703531 3f288354 3f2f92ad 3e502018 - -
        ev 22
        run 5 17
        = 1 50a89893 4450ddc5 c4f42933 43f98298 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 6
        ev 23
        run 10 17
        = 11 77f2cb57 44632340 c4fbc6e8 43d72b03 bf0024b0 3e9e7f1b 3f18d9ed bf0b8a55 - -
        run 10 17
        = 11 c9370227 446dc971 c5001ba1 43c326fd bf18adf6 3e8aa485 3ef1bdae bf170783 - -
        run 10 17
        = 11 9ef44a6c 4474b01f c5018bd4 43b62e6c bf27766c 3e7478f0 3ec031d6 bf1c9879 - -
        run 10 17
        = 11 a0cebdb0 447977bb c5028ad9 43ad3294 bf307e64 3e5b3a29 3e9b67e7 bf1f3308 - -
        run 10 17
        = 11 8b0bb76d 447cee63 c50343a3 43a6b00d bf361fe0 3e488214 3e80a6c2 bf205ccf - -
        run 10 17
        = 11 45a53489 447f8603 c503cdf2 43a1d0bb bf39b68a 3e3aec73 3e5acbb8 bf20d82e - -
        ev 22
        run 5 17
        = 1 21d98403 44693dc5 c4f63133 43fd9298 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 11
        ev 23
        run 10 170
        = 11 96ac99fb 44a24bc0 c4f3d377 439ff075 3e9a8f6e 3f28459d 3f214458 3e90cb34 - -
        run 10 170
        = 11 2fac996d 44a45990 c4f3b83a 439bba8d 3e9df58e 3f2859c9 3f1f5b2d 3e9527f4 - -
        run 10 170
        = 11 a203dcbe 44a4a38f c4f3b465 439b22db 3e9cad88 3f28a990 3f1fa7b2 3e93d07c - -
        run 10 170
        = 11 ec11a915 44a4aee1 c4f3b3cf 439b0ba7 3e9b5210 3f28f993 3f1ffc6c 3e926182 - -
        run 10 170
        = 11 271e42b1 44a4b0a1 c4f3b3b7 439b080f 3e99f595 3f2948d1 3f20508b 3e90f17c - -
        run 10 170
        = 11 696feb38 44a4b0e8 c4f3b3b5 439b0782 3e989862 3f299746 3f20a3ed 3e8f80c9 - -
        ev 22
        run 5 17
        = 1 519d2652 4480cee3 c4f83933 4400d14d beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 12
        ev 23
        run 10 170
        = 11 7fa5a66b 449bb23c c50751c7 439c8f57 bf3fcd04 3e1afce0 3e09f0aa bf216cb3 - -
        run 10 170
        = 11 c909116b 449d1406 c507e53f 43975d66 bf3fea1e 3e161350 3dfdd2f0 bf2224b4 - -
        run 10 170
        = 11 03333008 449d4601 c507fa14 4396a18c bf3f3c70 3e15777c 3dfebb06 bf22f4b6 - -
        run 10 170
        = 11 c9225c17 449d4da5 c507fd45 439684cd bf3e8ac0 3e14ec4c 3dfffe33 bf23c464 - -
        run 10 170
        = 11 74dc383f 449d4ed4 c507fdc3 4396805a bf3dd822 3e1460b0 3e00a0d2 bf249352 - -
        run 10 170
        = 11 d041f076 449d4f04 c507fdd7 43967fa8 bf3d24a2 3e13d465 3e0141f4 bf25617e - -
        gone 9
        run 2 16
        = 11 1d4fa8c0 449d4f04 c507fdd7 43967fa7 bf3d2246 3e13d28d 3e014410 bf256431 - -
        ev 22
        run 2 16
        = 1 1a19cf15 449d4f04 c507fdd7 43967fa7 bf3d2246 3e13d28d 3e014410 bf256431 - 1e,2b,2b
        ev 23
        run 2 16
        = 11 936a115d 449d4f04 c507fdd7 43967fa7 bf3d1fa3 3e13d07d 3e01466d bf256736 - 4b
        """;
}
