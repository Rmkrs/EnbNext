namespace EnbNext.Net7.Tests;

/// <summary>What retail's own listing does; <see cref="EnbCameraTestWorld"/> replays it.</summary>
internal static class EnbCameraTraceCTests
{
    internal const string Trace = """
        # without the ship at the end
        set height 12.5
        obj 40 2 3000 0 0 0
        fixed 40 9000 4000 -1000 0 0 0 1 0 0 0
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 5 16
        = 1 f81b1909 4436f6b2 c4f2009b 43f5316a beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 22
        run 3 16
        = 1 ee7b2795 44370da6 c4f20284 43f5353e beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set land 40
        ev 8
        run 5 50
        = 5 5f29af08 45f41779 454225bb c4499218 bf16779b 3f2269ca 3ebd414f beadeee6 - 44
        gone 9
        run 2 50
        = 5 ceb3be60 45f41779 454225bb c4499218 bf16a12a 3f22433f 3ebd6dd0 beadbe6d - -
        ev 22
        run 2 50
        = 1 3bc64d8d 45f41779 454225bb c4499218 bf16a12a 3f22433f 3ebd6dd0 beadbe6d - 61,1e,2b,2b
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 5 16
        = 1 9899851c 44369cd6 c4f1f91e 43f52270 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 22
        run 3 16
        = 1 91c44b94 4436b84d c4f1fb67 43f52705 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set land 40
        ev 13
        run 5 50
        = 7 833b58fd 447de7be c4ed79de 42e10000 bd67e868 3f7b55a0 3e397635 bc2b2070 - 47
        gone 9
        run 2 50
        = 7 657be95d 447de7be c4ed79de 42e10000 bd67e868 3f7b55a0 3e397635 bc2b2070 - -
        ev 22
        run 2 50
        = 1 2ca59971 447de7be c4ed79de 42e10000 bd67e868 3f7b55a0 3e397635 bc2b2070 - 64,1e,2b,2b
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 5 16
        = 1 586fcf60 446fc70b c4ee6342 433c267d bde661e7 3f719f67 3e97fa63 bdbbc1b0 - -
        ev 22
        run 3 16
        = 1 50aaf907 44699485 c4eed003 435e4b00 be1042ea 3f6a1b0a 3eb5c204 be08dee5 - -
        set land 40
        ev 17
        run 5 50
        = 9 ff4294bc 447a7733 c4ec4b50 43ddc096 bc994d95 3ebdd8ee 3f6d6685 bd3fb3d6 - 6a
        gone 9
        run 2 50
        = 9 7c248ee5 447a7733 c4ec4b50 43ddc096 bc994d95 3ebdd8ee 3f6d6685 bd3fb3d6 - 7c,7c
        ev 22
        run 2 50
        = 1 2e6a2c75 447a7733 c4ec4b50 43ddc096 bc994d95 3ebdd8ee 3f6d6685 bd3fb3d6 - be,1e,2b,2b
        # to the planet
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        whole
        obj 40 2 3000 0 0 0
        fixed 40 9000 4000 -1000 0 0 0 1 0 0 0
        set seed 5
        set land 40
        ev 8
        run 10 16
        = 5 7319cef8 45f4191d 454221a2 c4498d30 bf1664ea 3f227a30 3ebd24a5 beae1175 - 44
        run 10 16
        = 5 bdc1ab45 45f4191d 454221a2 c4498d30 bf16a76a 3f223c88 3ebd6be2 beadc3ee - -
        run 10 16
        = 5 a282628f 45f4191d 454221a2 c4498d30 bf16e9d1 3f21fec6 3ebdb2fe bead7648 - -
        run 10 16
        = 5 bc6628f4 45f4191d 454221a2 c4498d30 bf172c1f 3f21c0e7 3ebdf9fb bead2887 - -
        run 10 16
        = 5 92aa8b2b 45f4191d 454221a2 c4498d30 bf176e54 3f2182ef 3ebe40d7 beacdaa7 - -
        run 10 16
        = 5 0da4df3b 45f4191d 454221a2 c4498d30 bf17b06f 3f2144da 3ebe8796 beac8cac - -
        run 10 16
        = 5 b1779074 45f4191d 454221a2 c4498d30 bf17f270 3f2106ab 3ebece31 beac3e92 - -
        run 10 16
        = 5 728a33c2 45f4191d 454221a2 c4498d30 bf183457 3f20c861 3ebf14af beabf05c - -
        run 10 16
        = 5 b80dc9f8 45f4191d 454221a2 c4498d30 bf187627 3f2089fb 3ebf5b0d beaba20a - -
        run 10 16
        = 5 48e16c42 45f4191d 454221a2 c4498d30 bf18b7dc 3f204b7b 3ebfa14a beab539b - -
        run 10 16
        = 5 d4d21ff8 45f4191d 454221a2 c4498d30 bf18f976 3f200ce0 3ebfe766 beab050e - -
        run 10 16
        = 5 664c2f42 45f4191d 454221a2 c4498d30 bf193af9 3f1fce2a 3ec02d63 beaab666 - -
        run 10 16
        = 5 0bf428ba 45f4191d 454221a2 c4498d30 bf197c61 3f1f8f59 3ec07340 beaa67a0 - -
        run 10 16
        = 5 708f76c2 45f4191d 454221a2 c4498d30 bf19bdae 3f1f506e 3ec0b8fb beaa18bd - -
        run 10 16
        = 5 784b9596 45f4191d 454221a2 c4498d30 bf19fee2 3f1f1168 3ec0fe96 bea9c9bf - -
        run 10 16
        = 5 7f75ffe0 45f4191d 454221a2 c4498d30 bf1a3ffd 3f1ed247 3ec14412 bea97aa3 - -
        run 10 16
        = 5 513f5ff7 45f4191d 454221a2 c4498d30 bf1a80fe 3f1e930b 3ec1896d bea92b6c - -
        run 10 16
        = 5 dfbd8425 45f4191d 454221a2 c4498d30 bf1ac1e5 3f1e53b5 3ec1cea8 bea8dc18 - -
        run 10 16
        = 5 4f4ad12b 45f4191d 454221a2 c4498d30 bf1b02b1 3f1e1444 3ec213c1 bea88ca8 - -
        run 10 16
        = 5 fe9bf4ec 45f4191d 454221a2 c4498d30 bf1b4365 3f1dd4b9 3ec258bb bea83d1c - -
        run 10 16
        = 5 245b76aa 45f4191d 454221a2 c4498d30 bf1b83fd 3f1d9513 3ec29d94 bea7ed73 - -
        run 10 16
        = 5 cce704cf 45f4191d 454221a2 c4498d30 bf1bc47c 3f1d5553 3ec2e24d bea79dae - -
        run 10 16
        = 5 f6e60a4a 45f4191d 454221a2 c4498d30 bf1c04e0 3f1d1578 3ec326e4 bea74dcd - -
        run 10 16
        = 5 ebd5e24a 45f4191d 454221a2 c4498d30 bf1c452b 3f1cd583 3ec36b5b bea6fdd0 - -
        run 10 16
        = 5 85f0135c 45f4191d 454221a2 c4498d30 bf1c855b 3f1c9574 3ec3afb0 bea6adb6 - -
        run 10 16
        = 0 4cec2ca4 45f4191d 454221a2 c4498d30 3f1c922e bf1c88a2 bec3bd58 3ea69daf 8.28.0 -
        run 10 16
        = 0 0923ce89 45f4191d 454221a2 c4498d30 3f1c922e bf1c88a2 bec3bd58 3ea69daf - -
        ev 22
        run 10 16
        = 1 a31056bd 448fe907 c4fabd8c 440355a6 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 900e97a2 44905424 c4facf66 44036780 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # to the planet, other chances
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 40 2 3000 0 0 0
        fixed 40 9000 4000 -1000 0 0 0 1 0 0 0
        ev 22
        run 3 17
        = 1 7c182119 44375783 c4f208ad 43f5418c beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 6
        set land 40
        ev 8
        run 10 66
        = 5 a24ca343 45f41b93 45421b7c c44985d5 3f5c2447 bdbc28dd bd422a95 3effea59 - 44
        run 10 66
        = 5 cbc928d9 45f41b93 45421b7c c44985d5 3f5bfb4f bdc7c767 bd34a65f 3f0008f6 - -
        run 10 66
        = 5 460da9a4 45f41b93 45421b7c c44985d5 3f5bcfe4 bdd363b8 bd272025 3f001b53 - -
        run 10 66
        = 5 816af323 45f41b93 45421b7c c44985d5 3f5ba206 bddefdad bd19980d 3f002c42 - -
        run 10 66
        = 5 8f5b73c6 45f41b93 45421b7c c44985d5 3f5b71b4 bdea9525 bd0c0e3e 3f003bc3 - -
        run 10 66
        = 5 c4509f39 45f41b93 45421b7c c44985d5 3f5b3eee bdf629fe bcfd05c2 3f0049d7 - -
        run 10 66
        = 0 78aaab04 45f41b93 45421b7c c44985d5 3f5b347d bdf87aa4 bcf79a72 3f004c7b 8.28.0 -
        ev 22
        run 3 17
        = 1 a7d99f50 4455b25c c4f4903f 43fa50b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 8
        set land 40
        ev 8
        run 10 66
        = 5 e31291d7 45f4584c 45418536 c448d1dd 3f5c2189 bdb5a888 bd3af04c 3f002a31 - 44
        run 10 66
        = 5 51af6ec2 45f4584c 45418536 c448d1dd 3f5bf9ef bdc146f5 bd2d6685 3f003d38 - -
        run 10 66
        = 5 b5df7886 45f4584c 45418536 c448d1dd 3f5bcfe3 bdcce33c bd1fdad0 3f004ed1 - -
        run 10 66
        = 5 dee76507 45f4584c 45418536 c448d1dd 3f5ba365 bdd87d3b bd124d55 3f005efb - -
        run 10 66
        = 5 829cf207 45f4584c 45418536 c448d1dd 3f5b7472 bde414cf bd04be35 3f006db6 - -
        run 10 66
        = 5 02c16137 45f4584c 45418536 c448d1dd 3f5b430d bdefa9d8 bcee5b31 3f007b04 - -
        run 10 66
        = 0 40f95c75 45f4584c 45418536 c448d1dd 3f5b38e1 bdf1fa87 bce8edd5 3f007d81 8.28.0 -
        ev 22
        run 3 17
        = 1 8ede12b7 4471125c c4f6d83f 43fee0b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 11
        set land 40
        ev 8
        run 10 66
        = 5 e1354172 45f49695 4540edb6 c4481c17 bf1877f9 3f2042f5 3ebcd1cd beaf697b - 44
        run 10 66
        = 5 7a426c7c 45f49695 4540edb6 c4481c17 bf1985e5 3f1f4075 3ebdf91e beae2978 - -
        run 10 66
        = 5 b2b46fde 45f49695 4540edb6 c4481c17 bf1a921d 3f1e3c2d 3ebf1e53 beace787 - -
        run 10 66
        = 5 7f541fcf 45f49695 4540edb6 c4481c17 bf1b9c9b 3f1d3622 3ec04166 beaba3a7 - -
        run 10 66
        = 5 7ee6ef43 45f49695 4540edb6 c4481c17 3f1ca55b bf1c2e56 bec16254 3eaa5ddc - -
        run 10 66
        = 5 cfd4ebe0 45f49695 4540edb6 c4481c17 3f1dac5e bf1b24cc bec28118 3ea9162b - -
        run 10 66
        = 0 4239bcf6 45f49695 4540edb6 c4481c17 3f1de0c2 bf1aef7b bec2ba30 3ea8d467 8.28.0 -
        # no planet, no option
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set land 41
        ev 8
        run 10 66
        = 5 9da7581e 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - 74,44
        run 10 66
        = 5 cd37d30c 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 66
        = 5 c434e0bd 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 66
        = 5 41ad0823 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 66
        = 5 7d7338bc 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 66
        = 5 2a8e371f 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 66
        = 0 73d82f1f 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 8.29.0 -
        ev 22
        run 3 17
        = 1 51d166a0 4454925c c4f4783f 43fa20b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 40 2 3000 0 0 0
        fixed 40 9000 4000 -1000 0 0 0 1 0 0 0
        set opt 27
        set land 40
        ev 8
        run 3 17
        = 0 339f17ba 4454925c c4f4783f 43fa20b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf 8.28.0 -
        ev 9
        run 3 17
        = 0 57d3c9e2 4454925c c4f4783f 43fa20b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - 83
        ev 13
        run 3 17
        = 1 d0008bc8 44584f16 c4f4c7f9 43fac025 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 3 17
        = 1 b12bbce6 44585dc5 c4f4c933 43fac298 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 17
        run 3 17
        = 0 26d3155a 44585dc5 c4f4c933 43fac298 beaeed21 3eb2dfb8 3f3e74dd bee95aaf 1b.9.0 -
        # down on land
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        whole
        set height 12.5
        ini Default SX -900
        ini Default SY 150
        ini Default SZ 2500
        ini Default UX 0.1
        ini Default UY 0.2
        ini Default UZ 0.9
        ini Default SpeedForward 700
        ini Default SpeedDown 350
        set seed 5
        ev 13
        run 10 16
        = 7 3c955799 4459a02f c4eb86a1 432ba99e bed19c14 3f6892ac 3d9cbb5c bd0d41bf - 47
        run 10 16
        = 7 d32e51ff 4459a02f c4eb86a1 432ba99e bed2e01b 3f682fdc 3da4319e bd151f84 - -
        run 10 16
        = 7 1285a22c 4459a02f c4eb86a1 432ba99e bed3d6cf 3f67e130 3daa7b4f bd1bbf5e - -
        run 10 16
        = 7 c0aaf069 4459a02f c4eb86a1 432ba99e bed474ba 3f67a954 3dafd2ca bd213f41 - -
        run 10 16
        = 7 899a95d3 4459a02f c4eb86a1 432ba99e bed4c962 3f67848f 3db46926 bd25d081 - -
        run 10 16
        = 7 48cfff6b 4459a02f c4eb86a1 432ba99e bed4e5f2 3f676ebf 3db8605a bd299c4b - -
        run 10 16
        = 7 62a523b8 4459a02f c4eb86a1 432ba99e bed4d448 3f676560 3dbbd3cc bd2cc1a5 - -
        run 10 16
        = 7 5250ecab 4459a02f c4eb86a1 432ba99e bed49806 3f676754 3dbedda4 bd2f59e5 - -
        run 10 16
        = 7 40d5ce91 4459a02f c4eb86a1 432ba99e bed4308a 3f67745d 3dc19967 bd317c34 - -
        run 10 16
        = 7 febe17c6 4459a02f c4eb86a1 432ba99e bed3991f 3f678d10 3dc42689 bd333f85 - -
        run 10 16
        = 7 451b4046 4459a02f c4eb86a1 432ba99e bed2c84c 3f67b2ec 3dc6ab2f bd34bbe7 - -
        run 10 16
        = 7 7b41cab8 4459a02f c4eb86a1 432ba99e bed1af5e 3f67e861 3dc956af bd360b95 - -
        run 10 16
        = 7 62a0a470 4459a02f c4eb86a1 432ba99e bed03d39 3f68300c 3dcc63c8 bd374ef4 - -
        run 10 16
        = 7 51acbbb6 4459a02f c4eb86a1 432ba99e bece6a81 3f6889c8 3dd01e55 bd38bd53 - -
        run 10 16
        = 7 a378172e 4459a02f c4eb86a1 432ba99e becc4696 3f68ef64 3dd4fc97 bd3ac81c - -
        run 10 16
        = 7 01cbd6b6 4459a02f c4eb86a1 432ba99e bec9ec3d 3f695688 3ddbcb9b bd3e3416 - -
        run 10 16
        = 7 b3ee306b 4459a02f c4eb86a1 432ba99e bec7706f 3f69b383 3de5d848 bd4425f2 - -
        run 10 16
        = 7 ac3ac851 4459a02f c4eb86a1 432ba99e bec4ebd8 3f69f510 3df52a49 bd4e5add - -
        run 10 16
        = 7 18bde72a 4459a02f c4eb86a1 432ba99e bec28b2d 3f69fbe7 3e067b4c bd5fa07a - -
        run 10 16
        = 7 91593e0b 4459a02f c4eb86a1 432ba99e bec09047 3f698f95 3e192765 bd7c8a86 - -
        run 10 16
        = 7 d3d6f08f 4459a02f c4eb86a1 432ba99e bebf3209 3f684e0e 3e366681 bd961f4b - -
        run 10 16
        = 7 55efe1fe 4459a02f c4eb86a1 432ba99e bebe513b 3f6595e6 3e62ec8f bdbc1c6d - -
        run 10 16
        = 7 7b64ef9c 4459a02f c4eb86a1 432ba99e bebd3587 3f6093ff 3e908cd2 bdf391c9 - -
        run 10 16
        = 7 b4a39e8c 4459a02f c4eb86a1 432ba99e bebb1be3 3f5916ca 3eb47b9e be1b8ee3 - -
        run 10 16
        = 7 3d2c5820 4459a02f c4eb86a1 432ba99e beb8e10d 3f5130bd 3ed26af3 be39f6bc - -
        run 10 16
        = 1 776bcc6a 448a9c27 c4f9db67 44027381 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 d44dfcf8 448af934 c4f9eae9 44028303 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 4dc56bbd 448b9993 c4fa05a3 44029dbd beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 bf0bf98a 448c7518 c4fa2a3a 4402c254 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # down by the pattern -1
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        bank 9 0.5
        set height 12.5
        ini Default SX 5000
        ini Default SpeedDown 1
        ini -1 SX -700
        ini -1 SY -250
        ini -1 SZ 1900
        ini -1 UX -0.2
        ini -1 UY 0.1
        ini -1 UZ 0.8
        ini -1 SpeedForward 500
        ini -1 SpeedDown 150
        set seed 7
        ev 13
        run 10 33
        = 7 4e2837ff 4459b8fd c4e0301c 43b22f78 bd7cd27c 3f7c1794 3e26545d bc26cfb0 - 47
        run 10 33
        = 7 c3af05c1 4459b8fd c4e0301c 43b22f78 bd993821 3f7b9252 3e2cfa73 bc52b450 - -
        run 10 33
        = 7 ea7e213c 4459b8fd c4e0301c 43b22f78 bdad810d 3f7b096a 3e34444a bc792ecc - -
        run 10 33
        = 7 df1b6ed8 4459b8fd c4e0301c 43b22f78 bdbdf9d1 3f7a72f5 3e3cc739 bc8f322d - -
        run 10 33
        = 7 3d5d728d 4459b8fd c4e0301c 43b22f78 bdccff4f 3f79b745 3e47cd89 bca405ca - -
        run 10 33
        = 7 20d85325 4459b8fd c4e0301c 43b22f78 bddcead9 3f78a91b 3e579c85 bcbf8e38 - -
        run 10 33
        = 7 89d0bebe 4459b8fd c4e0301c 43b22f78 bdf02268 3f76e9af 3e708517 bce9eabf - -
        run 10 33
        = 7 23539551 4459b8fd c4e0301c 43b22f78 be04dc26 3f739214 3e8d9a89 bd1a7b02 - -
        run 10 33
        = 7 58fbb20c 4459b8fd c4e0301c 43b22f78 be1672dd 3f6c0702 3eb52715 bd66f0dd - -
        run 10 33
        = 7 dddbb94e 4459b8fd c4e0301c 43b22f78 be283f74 3f590635 3efd7c8e bdc483e6 - -
        run 10 33
        = 7 0ae615ea 4459b8fd c4e0301c 43b22f78 be2bfa14 3f3512c0 3f2b0761 be226fe3 - -
        run 10 33
        = 7 f7a57510 4459b8fd c4e0301c 43b22f78 be2cf865 3f1b0d75 3f3fbe17 be55e66e - -
        run 10 33
        = 1 bd028fb8 4464edeb c4f5d536 43fcda9e beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 33
        = 1 52768edf 44662e39 c4f5efe6 43fd1000 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 33
        = 1 3f25d1bb 44683be2 c4f61bb5 43fd679c beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # it leans
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        obj 40 2 3000 0 0 0
        fixed 40 9000 4000 -1000 0 0 0 1 0 0 0
        bank 9 0.6
        set seed 5
        set land 40
        ev 8
        run 10 50
        = 5 1ff76ce5 45f4191d 454221a2 c4498d30 bf16e404 3f22042e 3ebdacc7 bead7d15 - 44
        run 10 50
        = 5 9fcbe34d 45f4191d 454221a2 c4498d30 bf17b2e8 3f214286 3ebe8a3c beac89be - -
        run 10 50
        = 5 5cbf21b2 45f4191d 454221a2 c4498d30 bf1880d6 3f207fd5 3ebf6679 beab954d - -
        run 10 50
        = 5 8e738b5d 45f4191d 454221a2 c4498d30 bf194dc9 3f1fbc1e 3ec0417c beaa9fc3 - -
        run 10 50
        = 5 375ba2e0 45f4191d 454221a2 c4498d30 bf1a19c1 3f1ef760 3ec11b45 bea9a922 - -
        run 10 50
        = 5 fe85f36b 45f4191d 454221a2 c4498d30 bf1ae4bd 3f1e319f 3ec1f3d0 bea8b169 - -
        run 10 50
        = 5 98f3aa37 45f4191d 454221a2 c4498d30 bf1baeba 3f1d6ada 3ec2cb1e bea7b89d - -
        run 10 50
        = 5 742ba568 45f4191d 454221a2 c4498d30 bf1c77ba 3f1ca313 3ec3a12e bea6bebe - -
        run 10 50
        = 0 85d905ba 45f4191d 454221a2 c4498d30 3f1c9fcd bf1c7b00 bec3cbd8 3ea68ca4 8.28.0 -
        ev 22
        run 3 17
        = 1 94ac0675 445c125c c4f5183f 43fb60b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        bank 9 0.6
        ev 17
        run 10 66
        = 9 4266e431 4485af60 c5031e83 43d3e268 3ef59319 be6a6a78 bebacfcc 3f43b451 - 6a
        run 10 66
        = 9 f4092aac 4485af60 c5031e83 43d3e268 3f3271b1 bea8947c be8b4a20 3f137097 - -
        run 10 66
        = 9 ac4da338 4485af60 c5031e83 43d3e268 3f53663c bec29ebd be3266b6 3ec1c83c - -
        run 10 66
        = 9 3d3c8bf0 444bfa02 c5115b9e 4492efcc be86d304 3f4f6062 3eff16bb be25d818 - -
        run 10 66
        = 9 dae3664d 444bfa02 c5115b9e 4492efcc 3e51a694 3f6ea373 3e954a04 3d83279b - -
        run 10 66
        = 9 d8a631ba 444bfa02 c5115b9e 4492efcc 3e7794b9 3f6c871f 3e92d6df 3d99b387 - -
        run 10 66
        = 9 2d6333a0 444bfa02 c5115b9e 4492efcc 3e82652d 3f6babd0 3e92188d 3da1aaf0 - -
        run 10 66
        = 0 c84c95b3 444bfa02 c5115b9e 4492efcc 3e84eda0 3f6b535f 3e91d359 3da4bea7 1b.9.0 -
        run 10 66
        = 0 d831784a 444bfa02 c5115b9e 4492efcc 3e84eda0 3f6b535f 3e91d359 3da4bea7 - -
        # down on high land
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        set height 1200
        set seed 15
        ev 13
        run 10 50
        = 7 890be64a 445a1c33 c4f15607 44a28000 bdbbca09 3f77f76f 3e6b8231 bcb25ac6 - 47
        run 10 50
        = 7 5eb3d612 445a1c33 c4f15607 44a28000 bdc4134a 3f77523b 3e7452c1 bcc1b2d8 - -
        run 10 50
        = 7 a6ae1eb7 445a1c33 c4f15607 44a28000 bdd19787 3f75f96c 3e831c50 bcdf6f8b - -
        run 10 50
        = 7 cdabc997 445a1c33 c4f15607 44a28000 bde86175 3f72bc02 3e96dfc7 bd10704e - -
        run 10 50
        = 7 239e40d4 445a1c33 c4f15607 44a28000 be068694 3f66d2ab 3ed0c0b3 bd735372 - -
        run 10 50
        = 7 b5b6c1dd 445a1c33 c4f15607 44a28000 bde420b4 3f0a5a90 3f511a1e be2c642b - -
        run 10 50
        = 7 1b46af87 445a1c33 c4f15607 44a28000 bd3f609b 3e028892 3f6e232f beae9197 - -
        run 10 50
        = 7 5e05a5b5 445a1c33 c4f15607 44a28000 3d17b134 bd812b8a bf5c2a64 3f0146e2 - -
        run 10 50
        = 1 dc9d5d75 4455ca3b c4f4923c 43fa54aa beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # no land
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        ev 13
        run 10 50
        = 7 00926a17 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - 7a,47
        run 10 50
        = 7 c4c1768e 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 21a09cc4 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 59b80d8d 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 857e3863 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 3d22643c 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 b9a0c7c7 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 7 99ac6717 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 50
        = 1 b9a05379 4455ca3b c4f4923c 43fa54aa beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # up from the planet
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        whole
        pic 9 ship 0 0 0 0 0 0 1
        set seed 5
        ev 17
        run 10 16
        = 9 1fce109c 448a48c2 c4f1de61 43cd702f 3e3d47ed 3ec2dd23 3f50a665 3ecaac13 - 6a
        run 10 16
        = 9 8c72e04e 448a48c2 c4f1de61 43cd702f 3e5094d9 3ed6d9e6 3f4bb64c 3ec5c475 - -
        run 10 16
        = 9 86000080 448a48c2 c4f1de61 43cd702f 3e661a00 3eed3cae 3f4573a3 3ebf834a - -
        run 10 16
        = 9 fb9f7a8f 448a48c2 c4f1de61 43cd702f 3e7d9212 3f02e00b 3f3d9d4e 3eb7b063 - -
        run 10 16
        = 9 65bb6477 448a48c2 c4f1de61 43cd702f 3e8b2beb 3f0fdb3b 3f340a74 3eae2d78 - -
        run 10 16
        = 9 a36682a5 448a48c2 c4f1de61 43cd702f 3e97b21e 3f1d019c 3f28c611 3ea310af - -
        run 10 16
        = 9 c29e46b6 448a48c2 c4f1de61 43cd702f 3ea3bcd1 3f29a1fd 3f1c23c1 3e96b6a0 - -
        run 10 16
        = 9 12edef32 448a48c2 c4f1de61 43cd702f 3eaebc77 3f351393 3f0ebaad 3e89bb4d - -
        run 10 16
        = 9 ef8c8c44 448a48c2 c4f1de61 43cd702f 3eb859a3 3f3ee214 3f0141f0 3e79aae1 - -
        run 10 16
        = 9 50aabf00 448a48c2 c4f1de61 43cd702f 3ec08361 3f46e108 3ee8c3d5 3e615084 - -
        run 10 16
        = 9 07aff340 448a48c2 c4f1de61 43cd702f 3ec75e10 3f4d21be 3ed129b9 3e4b490b - -
        run 10 16
        = 9 0ae4357e 448a48c2 c4f1de61 43cd702f 3ecd2326 3f51db4f 3ebc3fe3 3e38041f - -
        run 10 16
        = 9 2e78b815 44917afa c4ae9996 44a5a702 3d2593ab 3ea49acb 3f704bdb 3df1b72f - -
        run 10 16
        = 9 ac3c5f38 44917afa c4ae9996 44a5a702 3d5858eb 3ea482e0 3f6ed79f 3e1d0cbc - -
        run 10 16
        = 9 ff6491db 44917afa c4ae9996 44a5a702 3da74749 3ea5d650 3f69f86f 3e6c0102 - -
        run 10 16
        = 9 5e29e497 44917afa c4ae9996 44a5a702 3e591711 3eba7546 3f48a3d3 3ee99a0d - -
        run 10 16
        = 9 34e91280 44917afa c4ae9996 44a5a702 3f50a481 3eb208c4 3e3a42bc 3eda488b - -
        run 10 16
        = 9 2fff1c94 44917afa c4ae9996 44a5a702 3f6b679c 3e2360e0 3d7b7870 3eb52a95 - -
        run 10 16
        = 9 d5fd9005 44917afa c4ae9996 44a5a702 3f6f6d89 3dbbf503 3d08bdbb 3eae2fcf - -
        run 10 16
        = 9 08623433 44917afa c4ae9996 44a5a702 3f70a5ca 3d739add 3cadbae1 3eab9ef6 - -
        run 10 16
        = 9 df0f5ee3 44917afa c4ae9996 44a5a702 3f7129b4 3d272566 3c6c1dbf 3eaa565f - -
        run 10 16
        = 9 500d115f 44917afa c4ae9996 44a5a702 3f716cde 3ceb0e1d 3c251aae 3ea99423 - -
        run 10 16
        = 9 cc622415 44917afa c4ae9996 44a5a702 3f719365 3ca58fb5 3be7c17a 3ea914c2 - -
        run 10 16
        = 9 becdf2f5 44917afa c4ae9996 44a5a702 3f71ab67 3c647118 3b9f7ee2 3ea8bb29 - -
        run 10 16
        = 9 f7f9a85c 44917afa c4ae9996 44a5a702 3f71bb4a 3c1584a2 3b5068eb 3ea878d9 - -
        run 10 16
        = 9 73c8681e 44917afa c4ae9996 44a5a702 3f71c64f 3badf3e7 3af22399 3ea845e2 - -
        run 10 16
        = 9 9ce73b03 44917afa c4ae9996 44a5a702 3f71ce3c 3b10cfc2 3a495c44 3ea81d83 - -
        run 10 16
        = 9 bb3f6855 44917afa c4ae9996 44a5a702 3f71d41c b9baad25 b901acf9 3ea7fcc8 - -
        run 10 16
        = 9 d35a5fd2 44917afa c4ae9996 44a5a702 3f71d891 bb24d3bd ba64d5d9 3ea7e1b6 - -
        run 10 16
        = 9 c97b7e52 44917afa c4ae9996 44a5a702 3f71dc05 bb8ec482 bac617e8 3ea7caf7 - -
        run 10 16
        = 9 e2a80e30 44917afa c4ae9996 44a5a702 3f71debe bbc2dbfb bb071e76 3ea7b796 - -
        run 10 16
        = 0 6a057bcf 44917afa c4ae9996 44a5a702 3f71dfac bbd5c0b4 bb14319c 3ea7b09d 1b.9.0 -
        run 10 16
        = 0 5b5230cd 44917afa c4ae9996 44a5a702 3f71dfac bbd5c0b4 bb14319c 3ea7b09d - -
        run 10 16
        = 0 939f3c49 44917afa c4ae9996 44a5a702 3f71dfac bbd5c0b4 bb14319c 3ea7b09d - -
        ev 22
        run 10 16
        = 1 0f7c4eb5 449d0907 c4fced8c 440585a6 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 16
        = 1 3d24f3da 449d7424 c4fcff66 44059780 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        # up from the planet, other chances
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        ev 22
        run 3 17
        = 1 7c182119 44375783 c4f208ad 43f5418c beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 6
        ev 17
        run 10 66
        = 9 ad38b785 44889755 c4ef9aa8 43cdac96 3e3868fb 3f031db9 3f4ad072 3e8ea01d - 6a
        run 10 66
        = 9 7f5163b0 44889755 c4ef9aa8 43cdac96 3e8354d1 3f39acf9 3f1a30f5 3e5a1fb0 - -
        run 10 66
        = 9 15ff2774 44889755 c4ef9aa8 43cdac96 3e9ce83f 3f59d380 3ecd8c93 3e14104c - -
        run 10 66
        = 9 e7785b89 44bbba14 c51f8f16 44beea26 3e96c0c2 3e2959f9 3eec01c7 3f521697 - -
        run 10 66
        = 9 2fac625a 44bbba14 c51f8f16 44beea26 be0c03b2 3f711ed9 3e9b7d63 bd349496 - -
        run 10 66
        = 9 45dfada3 44bbba14 c51f8f16 44beea26 be5c060c 3f6db5f2 3e96fb21 bd8bbf41 - -
        run 10 66
        = 9 596543c1 44bbba14 c51f8f16 44beea26 be6faf89 3f6c8675 3e9630d0 bd983292 - -
        run 10 66
        = 0 c1132b70 44bbba14 c51f8f16 44beea26 be766ee9 3f6c15fe 3e95f296 bd9c8504 1b.9.0 -
        run 10 66
        = 0 9d2a95c1 44bbba14 c51f8f16 44beea26 be766ee9 3f6c15fe 3e95f296 bd9c8504 - -
        ev 22
        run 3 17
        = 1 da4c6e23 445d325c c4f5303f 43fb90b1 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 9
        ev 17
        run 10 66
        = 9 c9dca4f8 4490f90f c4ef4813 43d3a1ca bad8c4a8 3f0b06e4 3f56f53b bb279446 - 6a
        run 10 66
        = 9 1fa8562a 4490f90f c4ef4813 43d3a1ca baf7a715 3f44b611 3f23d483 bace41ab - -
        run 10 66
        = 9 636b70e6 4490f90f c4ef4813 43d3a1ca b9af408c 3f677871 3edab330 b9259550 - -
        run 10 66
        = 9 fe305295 44cd69d1 c521c98d 4479696b 3f2bbb9d be39c96b be403d98 3f31b2d0 - -
        run 10 66
        = 9 08e4e708 44cd69d1 c521c98d 4479696b bed472eb 3f466506 3ed72a33 be66683a - -
        run 10 66
        = 9 38640223 44cd69d1 c521c98d 4479696b bec83160 3f497c1c 3edac9be be59629c - -
        run 10 66
        = 9 d6ea4371 44cd69d1 c521c98d 4479696b bec4153e 3f4a71a2 3edc049c be551adc - -
        run 10 66
        = 0 eca6fa38 44cd69d1 c521c98d 4479696b bec286c4 3f4acc1b 3edc7c6d be537e66 1b.9.0 -
        run 10 66
        = 0 701f3d13 44cd69d1 c521c98d 4479696b bec286c4 3f4acc1b 3edc7c6d be537e66 - -
        ev 22
        run 3 17
        = 1 1f7d61a5 4480092e c4f8183f 4400b059 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 14
        ev 17
        run 10 66
        = 9 a685f67b 44958e51 c4fac10e 43d9afcc be96185c 3ee7e69c 3f34f324 beea3c3b - 6a
        run 10 66
        = 9 8ac9c4a5 44958e51 c4fac10e 43d9afcc bed7889d 3f239f26 3f099b94 beb5442e - -
        run 10 66
        = 9 2c6ec851 44958e51 c4fac10e 43d9afcc bf01e2f1 3f3ff2d2 3eb41825 be73baea - -
        run 10 66
        = 9 1c54ee46 443ae02f c4d48124 449b3f18 3ecada1c be8e7d4c bf00c01f 3f374af7 - -
        run 10 66
        = 9 ac37028f 443ae02f c4d48124 449b3f18 3f5f9817 3e9c3ec7 3e002de1 3eb76e28 - -
        run 10 66
        = 9 6d5cb6be 443ae02f c4d48124 449b3f18 3f5ca07b 3eaf43d6 3e0d7a12 3eb217fd - -
        run 10 66
        = 9 3abe322f 443ae02f c4d48124 449b3f18 3f5b8f7a 3eb53f77 3e11b6e2 3eb0840c - -
        run 10 66
        = 0 07f167a2 443ae02f c4d48124 449b3f18 3f5b2629 3eb776ba 3e134b17 3eaff170 1b.9.0 -
        run 10 66
        = 0 ecdd1386 443ae02f c4d48124 449b3f18 3f5b2629 3eb776ba 3e134b17 3eaff170 - -
        # up between one thing
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 5
        hits 0.5 1
        ev 17
        run 10 66
        = 9 db8ff6dd 44687ec0 c501aa83 43cd702f 3ef80cce be6e376d bebae5f5 3f429d05 - 6a
        run 10 66
        = 9 3620afd7 44687ec0 c501aa83 43cd702f 3f32c28a bea98789 be8b3850 3f12ccd7 - -
        run 10 66
        = 9 81101046 44687ec0 c501aa83 43cd702f 3f531c7c bec286d0 be338e01 3ec2dce5 - -
        run 10 66
        = 9 4c3d4774 44291a02 c50fe79e 44912ab0 be86d304 3f4f6062 3eff16bb be25d818 - -
        run 10 66
        = 9 97a7eee6 44291a02 c50fe79e 44912ab0 3e51a694 3f6ea373 3e954a07 3d83279e - -
        run 10 66
        = 9 a688b806 44291a02 c50fe79e 44912ab0 3e7794b9 3f6c871f 3e92d6df 3d99b387 - -
        run 10 66
        = 9 2926bf59 44291a02 c50fe79e 44912ab0 3e82652d 3f6babd0 3e92188d 3da1aaf0 - -
        run 10 66
        = 0 eab7181c 44291a02 c50fe79e 44912ab0 3e84ed9e 3f6b5360 3e91d358 3da4bea5 1b.9.0 -
        run 10 66
        = 0 62475f7e 44291a02 c50fe79e 44912ab0 3e84ed9e 3f6b5360 3e91d358 3da4bea5 - -
        # up between four things
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 5
        hits 0.9 0.5 0.2 0.1 1
        ev 17
        run 10 66
        = 9 1b0e8b6f 446639bb c4f2ee30 43cd702f be84722a 3ef3b857 3f3d0fef becd7c68 - 6a
        run 10 66
        = 9 320a5ce9 446639bb c4f2ee30 43cd702f bebc6e96 3f2c7c0d 3f0ff614 be9d4581 - -
        run 10 66
        = 9 f7efc39e 446639bb c4f2ee30 43cd702f bedf49f8 3f4ab56e 3ebfc0c4 be533890 - -
        run 10 66
        = 9 74d90844 44b7ed28 c4e8f656 4496e812 3f3dcde1 3e299b4f 3e112d72 3f227747 - -
        run 10 66
        = 9 ac42aedd 44b7ed28 c4e8f656 4496e812 3f5e51a9 becc1982 bdfbe192 3e892ed0 - -
        run 10 66
        = 9 003a8390 44b7ed28 c4e8f656 4496e812 3f59e4fb bedf2df4 be08839a 3e854803 - -
        run 10 66
        = 9 c5e7cb62 44b7ed28 c4e8f656 4496e812 3f584366 bee5942c be0c3507 3e84133d - -
        run 10 66
        = 0 a36121ec 44b7ed28 c4e8f656 4496e812 3f57a04a bee7fffc be0da09d 3e83a1bb 1b.9.0 -
        run 10 66
        = 0 c1ea81ba 44b7ed28 c4e8f656 4496e812 3f57a04a bee7fffc be0da09d 3e83a1bb - -
        # up between nine things
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 5
        hits 0.9 0.9 0.9 0.9 0.9 0.9 0.9 0.9 0.9 1
        ev 17
        run 10 66
        = 9 d2ef2cba 4467fe86 c50182cf 43cd702f 3ef623f9 be759bf2 bec0c96f 3f413438 - 6a
        run 10 66
        = 9 753721ae 4467fe86 c50182cf 43cd702f 3f308ed3 beafeb4c be9186b7 3f120dfd - -
        run 10 66
        = 9 55846500 4467fe86 c50182cf 43cd702f 3f504aaa bece3715 be3e7597 3ec0608d - -
        run 10 66
        = 9 7c8ae25f 44c9d7da c527102a 4489d59e 3ef6986c 3d930b94 3e03dfcc 3f5d2750 - -
        run 10 66
        = 9 2b1c4781 44c9d7da c527102a 4489d59e bed5452d 3f43ddd5 3edccdb4 be706c4e - -
        run 10 66
        = 9 dfdb6296 44c9d7da c527102a 4489d59e bec64cd5 3f48a13e 3edee329 be5c4c96 - -
        run 10 66
        = 9 770aea9f 44c9d7da c527102a 4489d59e bec1d4eb 3f49ee1e 3edf8550 be568e71 - -
        run 10 66
        = 0 b1dd413f 44c9d7da c527102a 4489d59e bec03440 3f4a6404 3edfc0cd be547dca 1b.9.0 -
        run 10 66
        = 0 2e001946 44c9d7da c527102a 4489d59e bec03440 3f4a6404 3edfc0cd be547dca - -
        # up between on every side
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        pic 9 ship 0 0 0 0 0 0 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 5
        hits 0.7
        ev 17
        run 10 66
        = 9 17e2b18d 4467fe86 c50182cf 43cd702f 3ef62ac0 be75c8e1 bec0dcd8 3f4129a5 - 6a
        run 10 66
        = 9 7fff78dd 4467fe86 c50182cf 43cd702f 3f30847e beb03b19 be91b924 3f11f5d5 - -
        run 10 66
        = 9 c42380f4 4467fe86 c50182cf 43cd702f 3f50411b bece5e48 be3e992c 3ec05719 - -
        run 10 66
        = 9 a062168b 447a6eb2 c504246b 44c6221c 3e6e4937 bc73953a bd7df595 3f786fcf - -
        run 10 66
        = 9 22292787 447a6eb2 c504246b 44c6221c 3f7efcdd bd8253f6 bb81841d 3d7d6635 - -
        run 10 66
        = 9 60750a80 447a6eb2 c504246b 44c6221c 3f7f617c bd828764 bae7d3dd 3ce2c94a - -
        run 10 66
        = 9 f0f278e7 447a6eb2 c504246b 44c6221c 3f7f703a bd828eeb ba9539f6 3c91fb3a - -
        run 10 66
        = 0 c6bfe88a 447a6eb2 c504246b 44c6221c 3f7f73f9 bd8290d8 ba6edb74 3c69a9bf 1b.9.0 -
        run 10 66
        = 0 fe8c182e 447a6eb2 c504246b 44c6221c 3f7f73f9 bd8290d8 ba6edb74 3c69a9bf - -
        # up while it waits, up without a picture
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        ev 17
        run 1 16
        = 0 3c60683b 00000000 00000000 00000000 00000000 00000000 00000000 3f800000 - -
        run 10 17
        = 1 61ab41c5 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        ev 17
        run 10 66
        = 9 c5018255 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - da,6a
        run 10 66
        = 9 bfb04e5a 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 9 1f500715 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 9 49570094 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 9 c282a606 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 9 02329001 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 9 88d745ec 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        run 10 66
        = 0 c222f087 4437361f c4f205e5 43f53bfb beaeed21 3eb2dfb8 3f3e74dd bee95aaf 1b.9.0 -
        """;
}
