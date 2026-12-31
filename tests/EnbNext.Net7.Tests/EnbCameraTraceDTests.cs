namespace EnbNext.Net7.Tests;

/// <summary>What retail's own listing does; <see cref="EnbCameraTestWorld"/> replays it.</summary>
internal static class EnbCameraTraceDTests
{
    internal const string Trace = """
        # over two points
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 60 37 60 0 0 0
        fixed 60 60000 3000 100 0 0 0 1 0 0 0
        obj 61 37 60 0 0 0
        fixed 61 90000 40000 100 0 0 0 1 0 0 0
        route 0 60
        set seed 5
        ev 2
        run 10 33
        = 2 68e3315c 44719122 c4ef650d 43bcf3a5 bc90074f 3f18b455 3f4bbff9 bdd114ee - -
        run 10 33
        = 2 f8ee11a7 44832208 c4ee770c 43a902b8 3e12050e 3f298c2f 3f3b1a40 3da9a40b - -
        run 10 33
        = 2 25ecc41d 448840ce c4ee014d 439f2526 3e546332 3f2f4e66 3f2dff38 3e2562a6 - -
        run 10 33
        = 2 fc0acfee 448b2e8d c4edbdf4 43998090 3e65e697 3f332c55 3f26eb87 3e3e76dd - -
        run 10 33
        = 2 6ba08686 448cfe9e c4ed9443 43960268 3e5dbfd2 3f36f500 3f23b915 3e3af14d - -
        run 10 33
        = 2 66a3c767 448e2be4 c4ed7932 4393bdee 3e46d335 3f3ac3b5 3f228c69 3e27eb32 - -
        ev 3
        run 5 33
        = 2 e546cb22 4490c306 c4ed3da0 438ec037 3e0a1411 3f415d6b 3f219f6c 3de6d2df - -
        line 9 1000 -2000 300 60000 3000 100 3
        run 10 50
        = 2 5737b0eb 4490c306 c4ed3da0 438ec037 3f018f59 befece01 befcdfea 3f00941f - -
        run 10 50
        = 2 59188fdb 4490c306 c4ed3da0 438ec037 3f037097 bef96774 bef8f48a 3f033408 - -
        run 10 50
        = 2 73680768 4490c306 c4ed3da0 438ec037 3f040230 bef7b9eb bef7b947 3f0401d9 - -
        run 10 50
        = 2 6bdb73cd 4490c306 c4ed3da0 438ec037 3f044876 bef6e8aa bef71f15 3f04659f - -
        run 10 50
        = 2 62d636f3 4490c306 c4ed3da0 438ec037 3f0471d8 bef66cd0 bef6c3a2 3f04a084 - -
        run 10 50
        = 2 2d3e2053 4490c306 c4ed3da0 438ec037 3f048d1f bef61af5 bef6871f 3f04c761 - -
        run 10 50
        = 2 7f6c913c 4490c306 c4ed3da0 438ec037 3f04a073 bef5e0d5 bef65c1c 3f04e2f2 - -
        run 10 50
        = 2 985767a4 4490c306 c4ed3da0 438ec037 3f04aedd bef5b56c bef63bf7 3f04f785 - -
        run 10 50
        = 2 d20f8fb7 4490c306 c4ed3da0 438ec037 3f04ba06 bef593c5 bef6230a 3f050775 - -
        run 10 50
        = 2 86bfcc01 4490c306 c4ed3da0 438ec037 3f04c2ec bef578ea bef60f22 3f05142c - -
        run 10 50
        = 2 ce569872 4490c306 c4ed3da0 438ec037 3f04ca2e bef562ff bef5fee1 3f051e8c - -
        run 10 50
        = 2 8c486cec 46918a70 c4170653 4399a8db 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 10f1e7ac 469d37b4 c3eeb7aa 43972056 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 a14c91e4 46a8e4f9 c3af62ad 439497d1 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 7813058a 46b4923d c3601b6c 43920f4c 3f0a39df beba1eee bed96598 3f211a30 - -
        run 10 50
        = 2 8740fa33 46c03f82 c2c2e2e5 438f86c8 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 183734a4 46cbecc7 41e9c3e0 438cfe42 3f0a39df beba1eef bed96598 3f211a30 - -
        run 10 50
        = 2 32ccc06c 46d79a0b 431be27e 438a75be 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 af8dc1d3 46e34750 438d4637 4387ed39 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 110ec744 46eef494 43cc9b2f 438564b4 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 46454f0e 46faa1d9 4405f813 4382dc2f 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 4563a07d 4703278f 4425a293 438053aa 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 3dc60a02 4708fe31 44454d0f 437b964a 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 6042075e 470ed4d4 4464f78b 43768540 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 f9d3a128 4714ab76 44825106 43717436 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 0c60984c 471a8218 44922644 436c632c 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 0a8109bb 472058bb 44a1fb82 43675222 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 37ffd03c 47262f5d 44b1d0c2 43624118 3f0a39e0 beba1eee bed96598 3f211a31 - -
        run 10 50
        = 2 9ffe66ff 472c05ff 44c1a600 435d3010 3f0a39e0 beba1eef bed96598 3f211a31 - -
        run 10 50
        = 2 8b9d194f 4731dca1 44d17b3e 43581f06 3f0a39e0 beba1eef bed96598 3f211a31 - -
        route 1 61
        line 9 60000 3000 100 90000 40000 100 3
        run 10 50
        = 2 6d3eadfb 476d959d 457121de 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 2911144e 47714651 459cfa01 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 2cd54333 4774f705 45c16313 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 1baae9af 4778a7b9 45e5cc24 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 add39d11 477c586d 46051a9a 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 f4060966 47800491 46174f24 43270d06 3f23ec01 bdfd1616 be131af9 3f3e8ecd - -
        run 10 50
        = 2 1f8bdede 4781dceb 462983ac 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 ea99663c 4783b545 463bb835 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 a16ce7d7 47858d9f 464decbe 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 7455f3b1 478765f9 46602147 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 2873f69c 47893e53 467255d0 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 df97cf77 478b16ad 4682452d 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 97c64198 478cef07 468b5f71 43270d06 3f23ec02 bdfd1614 be131af8 3f3e8ece - -
        run 10 50
        = 2 dbc2dac9 478ec761 469479b5 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 fd1e4a68 47909fbb 469d93fa 43270d06 3f23ec02 bdfd1612 be131af6 3f3e8ece - -
        run 10 50
        = 2 1ebadd13 47927815 46a6ae3e 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 45b9c664 4794506f 46afc883 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 a5cfa962 479628c9 46b8e2c7 43270d06 3f23ec02 bdfd1611 be131af5 3f3e8ecd - -
        run 10 50
        = 2 e877a1cb 47980123 46c1fd0c 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 2 6028ee7d 4799d97d 46cb1750 43270d06 3f23ec02 bdfd160e be131af4 3f3e8ecd - -
        run 10 50
        = 2 447f66b2 479bb1d7 46d43195 43270d06 3f23ec02 bdfd1612 be131af6 3f3e8ece - -
        run 10 50
        = 2 a6375e2a 479d8a31 46dd4bd9 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 f0d4e9a5 479f628b 46e6661e 43270d06 3f23ec02 bdfd1610 be131af6 3f3e8ece - -
        run 10 50
        = 2 f256800f 47a13ae5 46ef8062 43270d06 3f23ec02 bdfd160c be131af3 3f3e8ece - -
        ev 4
        run 10 50
        = 1 38f22d34 47a25d89 46f51a39 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 c58c940b 47a42ec2 46fe114d 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 03fb9bd2 47a60702 4703958c 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 46c1a022 47a7df5b 470822ad 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 10b4a0d4 47a9b7b5 470cafd0 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        run 10 50
        = 1 67e5285c 47ab900f 47113cf2 43270d06 3f23ec02 bdfd1613 be131af8 3f3e8ece - -
        # the end comes late
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 61 37 60 0 0 0
        fixed 61 90000 40000 100 0 0 0 1 0 0 0
        route 1 61
        set seed 6
        ev 2
        run 10 100
        = 2 2a549fd0 448437b0 c4e959cb 439da6c0 3e0751fe 3f339d23 3f3152e7 3dd1a1fa - -
        run 10 100
        = 2 b03d3dc2 44891081 c4e85127 439334f4 3e2104f0 3f38fcda 3f288cce 3e0f7171 - -
        run 10 100
        = 2 1f0162c8 448b1479 c4e7e31c 438edd1d 3df52eef 3f3c9fae 3f28241c 3dda8f10 - -
        line 9 1000 -2000 300 90000 40000 100 4
        run 10 100
        = 2 8fa9438f 448b1479 c4e7e31c 438edd1d 3f17f1ab bec56194 bec506f4 3f17abea - -
        run 10 100
        = 2 b70a8e84 448b1479 c4e7e31c 438edd1d 3f185a17 bec3773b bec37f21 3f186042 - -
        run 10 100
        = 2 46bc47fc 448b1479 c4e7e31c 438edd1d 3f187b9d bec2d80d bec2ff8a 3f189a84 - -
        run 10 100
        = 2 3d4440c6 448b1479 c4e7e31c 438edd1d 3f188c25 bec2893f bec2c04b 3f18b750 - -
        run 10 100
        = 2 111ca53d 448b1479 c4e7e31c 438edd1d 3f1895fe bec25a37 bec29a86 3f18c87b - -
        run 10 100
        = 2 d3f166c0 46af7935 45fa9b1a 439f7598 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 59fa2979 46cbbc0d 4617f9f2 439b6513 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 09ea01c0 46e7fee6 4632a657 4397548f 3f18a188 be865824 be9cb278 3f31bbc3 - -
        run 10 100
        = 2 bb9d68e8 470220df 464d52bc 4393440a 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 6ce42a2e 4710424c 4667ff20 438f3386 3f18a188 be865823 be9cb276 3f31bbc3 - -
        run 10 100
        = 2 349ebe35 471e63b8 468155c3 438b2302 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 1cd062ba 472c8525 468eabf5 4387127d 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 1302b493 473aa691 469c0228 438301f9 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 7d5274bf 4748c7fd 46a9585a 437de2e8 3f18a188 be865823 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 a8b8cbe8 4756e96a 46b6ae8c 4375c1e0 3f18a189 be865824 be9cb275 3f31bbc3 - -
        run 10 100
        = 2 f32f5e09 47650ad6 46c404bf 436da0d8 3f18a188 be865824 be9cb276 3f31bbc2 - -
        run 10 100
        = 2 6d61ca29 47732c42 46d15af1 43657fce 3f18a188 be865824 be9cb276 3f31bbc2 - -
        run 10 100
        = 2 dec2da43 4780a6d6 46deb124 435d5ec5 3f18a188 be865825 be9cb278 3f31bbc3 - -
        run 10 100
        = 2 48655519 4787b78d 46ec0756 43553dbd 3f18a189 be865824 be9cb276 3f31bbc3 - -
        run 10 100
        = 2 edfe1580 478ec843 46f95d88 434d1cb4 3f18a188 be865823 be9cb277 3f31bbc3 - -
        ev 4
        run 10 100
        = 1 40f90a92 4794feab 47028bd3 4345f6d7 3f18a188 be865823 be9cb276 3f31bbc3 - -
        run 10 100
        = 1 1561629e 479c0f61 470936ed 433dd5ce 3f18a188 be865823 be9cb276 3f31bbc3 - -
        run 10 100
        = 1 24e56ff6 47a32017 470fe206 4335b4c5 3f18a188 be865823 be9cb276 3f31bbc3 - -
        run 10 100
        = 1 e9befce9 47aa30ce 47168d1f 432d93bd 3f18a188 be865823 be9cb276 3f31bbc3 - -
        run 10 100
        = 1 f0f950b6 47b237da 471eee41 432429a5 3f1183c8 3ea41bfc 3ebdfade 3f292196 - -
        run 10 100
        = 1 76a56ad7 47b9464b 4725a1d2 431c08de 3e9b9ca0 3f13ed5c 3f2ba542 3eb46ad6 - -
        # without a way
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        set seed 9
        ev 2
        run 10 100
        = 2 a533fd77 44810e8a c50513cd 438daa98 bf4a7758 bda6960c 3bd42fc0 bf1b43b9 - -
        run 10 100
        = 2 8468e99d 4485426f c5066e3b 43820dca bf4e1525 bdceb842 bd85e162 bf14b8cc - -
        run 10 100
        = 2 441d8f04 4486fecd c506fd51 437a83ee 3f516207 3d626053 3d1e2609 3f1246e0 - -
        line 9 1000 -2000 300 90000 40000 100 4
        run 10 100
        = 2 10215ef2 4486fecd c506fd51 437a83ee 3f1bce5f bebc0358 beba0b8e 3f1a2ce2 - -
        run 10 100
        = 2 e42d2017 4486fecd c506fd51 437a83ee 3f1a4770 bebed775 bebe086a 3f19a00f - -
        run 10 100
        = 2 2f7c1c37 4486fecd c506fd51 437a83ee 3f19c449 bebfc648 bebf5ca5 3f196f97 - -
        run 10 100
        = 2 554eb538 4486fecd c506fd51 437a83ee 3f198290 bec03d30 bec006b9 3f195712 - -
        run 10 100
        = 2 c9dd952d 4486fecd c506fd51 437a83ee 3f195b15 bec08461 bec06cc1 3f194845 - -
        run 10 100
        = 2 0833a497 46af7935 45fa9b1a 439f7598 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 59fa2979 46cbbc0d 4617f9f2 439b6513 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 2 09ea01c0 46e7fee6 4632a657 4397548f 3f18a188 be865824 be9cb278 3f31bbc3 - -
        run 10 100
        = 2 bb9d68e8 470220df 464d52bc 4393440a 3f18a188 be865824 be9cb277 3f31bbc3 - -
        ev 4
        run 1 100
        = 2 d1c78ce1 47038a9e 464ffd93 4392dbfd 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 1 5cf79317 470ff76f 466771d0 438f490f 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 1 0c4db1c0 471e18db 46810f1a 438b388a 3f18a188 be865824 be9cb277 3f31bbc3 - -
        run 10 100
        = 1 4865c550 472c3a48 468e654d 43872806 3f18a188 be865824 be9cb277 3f31bbc3 - -
        # it stops at once
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 61 37 60 0 0 0
        fixed 61 90000 40000 100 0 0 0 1 0 0 0
        route 1 61
        ev 2
        run 5 33
        = 2 efdffe68 44582987 c4ee7fd4 43d1a4ac be484311 3f017919 3f49f6bd be9402bc - -
        ev 4
        run 3 33
        = 1 784a0a11 44594558 c4ee7d9d 43d12a7a be468953 3f01f4b6 3f49f406 be92f40b - -
        run 3 33
        = 1 237cb245 445552d5 c4ef12c5 43d67b3e be6417db 3ef64049 3f48fe1e bea4076a - -
        ev 2
        run 5 33
        = 2 c417e9f2 4469ee2c c4ecfe38 43c26638 bdd54bac 3f13406a 3f4a914a be37ac8f - -
        ev 3
        run 5 33
        = 2 ee45ddd1 448d1785 c4e81f2e 43935fde 3e34af0f 3f340de7 3f2afc3e 3e2b9549 - -
        ev 4
        run 3 33
        = 1 0f4ad717 4485f9a1 c4e9e3d2 43a39de7 3dda5b1e 3f3016ad 3f369b55 3da78963 - -
        run 5 33
        = 1 c8be0084 44759d83 c4ecc016 43bda52b bceef8c4 3f20bf78 3f45ed38 bdac94c0 - -
        run 5 33
        = 1 ad997e49 4468fac4 c4ee7942 43cd085e be002c4a 3f10943a 3f4a70c3 be4ce646 - -
        ev 3
        ev 4
        run 2 33
        = 1 7c2b9409 44656d12 c4eefcfd 43d18c70 be1e6bcf 3f0aae5f 3f4abc1b be711dd6 - -
        # a short way
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 61 37 60 0 0 0
        fixed 61 16100 -2000 100 0 0 0 1 0 0 0
        route 1 61
        ev 2
        run 3 33
        = 1 f3feffd5 443782f5 c4f20c4c 43f548cb beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 62 37 60 0 0 0
        fixed 62 16300 -2000 100 0 0 0 1 0 0 0
        route 1 62
        ev 2
        run 3 33
        = 2 4e451445 4452af22 c4f1421e 43db9e4d be60e006 3eebafdd 3f4b8888 bea813f0 - -
        ev 5
        run 3 33
        = 1 e2214361 444fd315 c4f16be9 43df1c9c be78fc22 3ee1e959 3f49ce7d beb4d916 - -
        route 0 61
        ev 2
        run 3 33
        = 2 118766dd 4462f5f8 c4f0e060 43ce43b8 be09b3b0 3f04ea0a 3f4fa3cb be6f02ec - -
        ev 5
        run 3 33
        = 1 cb9d33e6 445d82d9 c4f12700 43d46737 be3325f4 3efbf7f1 3f4e6805 be8e30ad - -
        set opt 30
        ev 2
        run 3 33
        = 1 054c8cd2 44595738 c4f1628f 43d94f01 be545954 3eefdc72 3f4cbc6c bea03826 - -
        # the beam
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 50 2 40 0 0 0
        fixed 50 2500 -2100 500 0 0 0 1 -9 0 0
        set seed 5
        set loot 50
        ev 15
        run 10 17
        = 8 991704e7 443a5038 c4fc6f37 43da0926 bed0b2ec 3ece4f56 3f2b6fc3 bef1ca79 - -
        run 10 17
        = 8 690be698 443c379e c5015b5a 43c9a517 bee7656f 3ee03a69 3f1c74a5 bef5c7bb - -
        run 10 17
        = 8 c688e221 443d7a01 c5036efb 43becdab bef6fb97 3eec1d30 3f1107ef bef780cc - -
        run 10 17
        = 8 71e9fe81 443e5c58 c504e43b 43b73111 bf00fefe 3ef422bd 3f086c47 bef8110b - -
        run 10 17
        = 8 232e1a10 443f01f1 c505f550 43b19f6f bf05061d 3ef9a56d 3f01ed67 bef805ae - -
        run 10 17
        = 8 30c1e743 443f7ec1 c506c326 43ad6ce0 bf081aa9 3efd804e 3ef9eb44 bef7a339 - -
        run 10 17
        = 8 bb348926 443fdef6 c50761cb 43aa30ac bf0a9771 3f002030 3ef21edc bef708ed - -
        run 10 17
        = 8 b10c0c82 44402a63 c507de2b 43a7a758 bf0cbbd5 3f0120f9 3eebc08d bef64288 - -
        run 10 17
        = 8 50f44f09 44406650 c50840fd 43a5a36c bf0eb68a 3f01e10f 3ee6440c bef55094 - -
        run 10 17
        = 8 042b59ce 4440966e c5089056 43a40526 bf10acfc 3f027496 3ee13910 bef42c02 - -
        run 10 17
        = 8 5fd7cd61 4440bd67 c508d09a 43a2b5aa bf12c0e4 3f02e85f 3edc3fc5 bef2c6e6 - -
        run 10 17
        = 8 3b54aa3f 4440dd2d c50904fe 43a1a41d bf151539 3f03432e 3ed6fd5d bef10abf - -
        run 10 17
        = 8 f5d9619e 4440f739 c5092ff5 43a0c3d4 bf17d3f1 3f03855e 3ed10f99 beeed466 - -
        run 10 17
        = 8 828421cd 44410cae c5095358 43a00b17 bf1b3659 3f03a59a 3ec9fc62 beebebca - -
        run 10 17
        = 8 f5950acb 44411e6c c5097099 439f725c bf1f933e 3f0386e5 3ec1190b bee7f45b - -
        run 10 17
        = 8 023969f3 44412d23 c50988dc 439ef3b1 bf2579f8 3f02db55 3eb56312 bee250d9 - -
        run 10 17
        = 8 24d8e717 4441395e c5099d09 439e8a60 bf2de7d4 3f00c6f7 3ea54b30 bed9fabb - -
        run 10 17
        = 8 739b0b75 44414391 c509add9 439e329e bf3aa5e3 3ef5386b 3e8eb9c2 becda562 - -
        run 10 17
        = 8 06cc81f7 44414c13 c509bbe0 439de95f bf4dee2e 3ed09a2d 3e6112c0 bebe9e39 - -
        run 10 17
        = 8 90c956d4 44415330 c509c79c 439dac23 bf62f7cf 3e81a548 3e173cac beb7319b - -
        run 10 17
        = 8 b40eab17 44415925 c509d16d 439d78e2 bf6d0580 3d86274e 3d802bc7 bebbd181 - -
        run 10 17
        = 8 33db9129 44415e22 c509d9a7 439d4df1 bf6aca78 bdc99deb bcd3cc16 bec548d0 - -
        run 10 17
        = 8 a374b2b7 44416252 c509e08e 439d29ee bf6172e1 be6520c9 bdda6c5d beceb579 - -
        run 10 17
        = 8 896464e5 444165d3 c509e658 439d0bb6 bf556ca0 bea0ca27 be334d34 bed699de - -
        run 10 17
        = 8 ff8e6682 444168c5 c509eb34 439cf256 bf494bad bec1238f be6c6a65 bedce1a9 - -
        run 10 17
        = 8 0c36cb47 44416b40 c509ef49 439cdd04 bf3e4775 bed76fdd be8d0f58 bee1d9b8 - -
        # the thing comes to the ship
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 50 2 40 0 0 0
        fixed 50 1420 -2000 300 0 0 0 1 -2 0 0
        set seed 5
        set loot 50
        ev 15
        run 10 17
        = 8 7cafdfa7 443bcd55 c4fd1e19 43debcdd bed3cd21 3ebcacea 3f28fb7f bf01deea - -
        run 10 17
        = 8 f55c0170 443e9913 c501e5d4 43d13545 beec42e5 3ec1672b 3f1806f3 bf0a4458 - -
        run 10 17
        = 8 74ca587a 444071ec c5041a86 43c84518 befcbf7e 3ec351c8 3f0b18b0 bf0fce8d - -
        run 10 17
        = 8 22fc2773 4441bda1 c505a6ad 43c1ffe4 bf040abd 3ec3a3c0 3f015fb2 bf13a14c - -
        run 10 17
        = 8 acc52774 4442b02c c506c857 43bd6a2b bf080715 3ec30369 3ef4267f bf16687a - -
        run 10 17
        = 8 fcc1a5ab 444366e8 c507a295 43b9f5db bf0ae6e1 3ec1c9f0 3ee91ab8 bf188aff - -
        run 10 17
        = 8 de3359fb 4443f3b5 c5084abd 43b74c7f bf0d08f0 3ec02751 3ee09aad bf1a47f2 - -
        run 10 17
        = 8 223545b8 44446212 c508ce89 43b53671 bf0eabd7 3ebe353b 3ed9e512 bf1bc70a - -
        run 10 17
        = 8 870fccc1 4444b9be c509373e 43b38e30 bf0ff980 3ebc00e9 3ed46af6 bf1d21f7 - -
        run 10 17
        = 8 f5b13840 44450021 c5098b4d 43b23993 bf117e7f 3eb98dc8 3eceffc4 bf1e43d2 - -
        run 10 17
        = 8 654b7d6e 4445391f c509cf5d 43b125c7 bf127f3d 3eb8b2a9 3ecbb43c bf1ea88e - -
        run 10 17
        = 8 c4051ac4 44456795 c50a06db 43b044ec bf130824 3eb91cd2 3eca3006 bf1e8715 - -
        run 10 17
        = 8 eb6645c3 44458dae c50a3459 43af8c93 bf133f52 3eba610e 3ec9e277 bf1e0d6c - -
        run 10 17
        = 8 465ee47d 4445ad0e c50a59d2 43aef4be bf133e61 3ebc32b3 3eca646a bf1d5a68 - -
        run 10 17
        = 8 90180173 4445c6fe c50a78cb 43ae7739 bf1316e0 3ebe5bbb 3ecb6d46 bf1c8314 - -
        run 10 17
        = 1 8a672336 445221ff c5069078 43c3bb49 bf06f36b 3ebf7088 3efbc236 bf156303 - -
        run 10 17
        = 1 2a112558 445cbd42 c503875a 43d49a4b bef4e905 3ebe068b 3f12a1b6 bf0d7728 - -
        run 10 17
        = 1 1f052087 446494fd c501983e 43dfba90 bee1be6d 3ebbe280 3f2072c9 bf0701f5 - -
        run 10 17
        = 1 60b5050d 446ae866 c50049d5 43e799e4 bed37fba 3eb9ce2a 3f29bf41 bf0207f7 - -
        run 10 17
        = 1 937c4743 4470556d c4fec003 43ed7449 bec9197f 3eb80deb 3f3012a2 befca098 - -
        run 10 17
        = 1 6d5be72f 447532f2 c4fd730f 43f1f84d bec196d0 3eb6ad40 3f346aa5 bef72d03 - -
        run 10 17
        = 1 7508b67b 4479b43d c4fc84fa 43f58e3f bebc33a3 3eb5a214 3f376c1c bef339a3 - -
        ev 15
        run 5 17
        = 1 484f90a8 447bdcba c4fc2931 43f7159e beba1d97 3eb53789 3f388ff0 bef1afc7 - -
        run 5 17
        = 1 875224f8 447df907 c4fbdc57 43f87853 beb85aaa 3eb4dc43 3f3983bb bef06245 - -
        # it stands on its point
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        fixed 9 1000 -2000 300 0 0 0 1 0 0 0
        run 10 17
        = 1 664692d0 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        obj 60 37 60 0 0 0
        fixed 60 60000 3000 100 0 0 0 1 0 0 0
        route 0 60
        set seed 6
        ev 2
        run 10 100
        = 2 88504fe5 44888f3e c5021fcd 43a0fe75 3f1d37ac 3e90fb80 3e9b11a4 3f2be841 - -
        run 10 100
        = 2 5409cc39 448e4bbf c5020378 439e766f 3f14a4dd 3eb30e36 3ec1e99c 3f2152c6 - -
        ev 3
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        fixed 60 1001 -2000 300 0 0 0 1 0 0 0
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        run 10 100
        = 2 633d6145 4490aa65 c501f7c4 439d6abc 3f137ad9 3eb70171 3ec66cb7 3f1fe7dd - -
        run 10 100
        = 2 908ab005 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 10 100
        = 2 9ade4fe5 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 10 100
        = 2 9ade4fe5 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 10 100
        = 2 9ade4fe5 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 10 100
        = 2 9ade4fe5 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        run 10 100
        = 2 cd0024c5 447a3000 c5062ecf 4386e49a 3f470fbf bb04164e bad59e2f 3f20f751 - -
        run 10 100
        = 2 84a96b2d 447a3000 c5062ecf 4386e49a 3f470fbf bb04164e bad59e2f 3f20f751 - -
        run 10 100
        = 2 84a96b2d 447a3000 c5062ecf 4386e49a 3f470fbf bb04164e bad59e2f 3f20f751 - -
        run 10 100
        = 2 84a96b2d 447a3000 c5062ecf 4386e49a 3f470fbf bb04164e bad59e2f 3f20f751 - -
        run 10 100
        = 2 8ea62379 442b0010 c5031c00 43b78683 3f065d58 bec62a43 bee65d80 3f1c32a0 - -
        # the beam takes another
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 50 2 40 0 0 0
        fixed 50 2500 -2100 500 0 0 0 1 -2 0 0
        obj 51 2 40 0 0 0
        fixed 51 3500 -2100 500 0 0 0 1 -20 0 0
        set seed 6
        set loot 50
        ev 15
        run 10 17
        = 8 df1ebff1 443c07d8 c4ec2876 43dc9d01 bec5262f 3ed79992 3f2f802a bee77f43 - -
        run 10 17
        = 8 986b9bb3 443f2c04 c4e861da 43ccc17e bed39619 3ef061a9 3f23d011 bee4971c - -
        run 10 17
        = 8 9ef3e7f1 444156e3 c4e5c6e7 43c1d07d bedd13b1 3f00a606 3f1b07e8 bee1aca9 - -
        run 10 17
        = 8 690713eb 4442e7e5 c4e3e4e5 43b9e82d bee3617b 3f067f73 3f149452 bedf1d43 - -
        run 10 17
        = 8 f18961a2 44441373 c4e27cd5 43b40002 bee798ae 3f0a9954 3f0fe7c2 bedcfbae - -
        set loot 51
        run 10 17
        = 8 85508fad 4447f88a c4e30935 43bad249 bee9a04f 3f0b9823 3f0d63ff beded36a - -
        run 10 17
        = 8 25676bc0 444ae622 c4e372bf 43bff31b beea3332 3f0cde6d 3f0bdf55 beded90a - -
        run 10 17
        = 8 d0b2b2c7 444d26bc c4e3c3ed 43c3e4f1 bee9729b 3f0e8b9c 3f0b26f9 bedd2b87 - -
        run 10 17
        = 8 1c3c30aa 444eea1a c4e40379 43c6fb77 bee73e7e 3f10d15d 3f0b2067 bed99d9a - -
        run 10 17
        = 8 41bba158 4450504d c4e435e7 43c96ed1 bee3100d 3f1408e7 3f0bcb73 bed39040 - -
        run 10 17
        = 8 fae17f18 44516fa9 c4e45e5d 43cb6616 bedb7e09 3f18e26c 3f0d4c99 bec98558 - -
        run 10 17
        = 8 7e691923 4452582f c4e47f1a 43ccfd53 becca131 3f20cd30 3f100aa1 beb7fbfc - -
        run 10 17
        = 8 440750da 445315a7 c4e499c7 43ce492b beabb96c 3f2de5d8 3f14f037 be978899 - -
        run 10 17
        = 8 dcfde135 4453b0ed c4e4afa4 43cf591b be59db23 3f3cf72e 3f1c6c5c be43b11e - -
        run 10 17
        = 8 bc7ec0e4 445430c5 c4e4c1a3 43d03901 bd823917 3f448df4 3f2262e7 bd82f7a8 - -
        run 10 17
        = 8 02ee25fb 44549a6c c4e4d084 43d0f20e 3d91802c 3f436909 3f23c218 3d641a7e - -
        run 10 17
        = 8 6b86a0e7 4454f206 c4e4dcd8 43d18b7a 3e3669cd 3f3d2afa 3f219285 3e1e4d1e - -
        gone 51
        run 10 17
        = 8 dd14460a 44553ad7 c4e4e717 43d20b01 3ce18aa8 3f39ddc5 3f2fda8e bc7bfd05 - -
        run 10 17
        = 8 3ac5e7ce 44557781 c4e4efa0 43d2753e bda796f2 3f318537 3f33e7b8 be0b9651 - -
        run 10 17
        = 8 57eb0256 4455aa23 c4e4f6c1 43d2cde8 be231f6c 3f28bf3b 3f337c9d be61a226 - -
        run 10 17
        = 8 46be47b9 4455d474 c4e4fcb6 43d31806 be5b249c 3f21323e 3f31646d be8e947a - -
        run 10 17
        = 8 a43ff594 4455f7de c4e501b3 43d3560d be817e54 3f1b3cf0 3f2ee0a9 bea340aa - -
        run 10 17
        = 8 05915353 4456158a c4e505e2 43d38a02 be8fd6b0 3f16c0c4 3f2c74cd beb1b7fc - -
        run 10 17
        = 1 cfadb8cd 44681277 c4eb2c85 43e223c2 be9a36b1 3f05d677 3f333118 bec3a2a4 - -
        run 10 17
        = 1 ddc39cda 447459ea c4ef1d15 43eb75cd bea0ef5c 3ef2a44d 3f373c47 becf873e - -
        run 10 17
        = 1 a9e4458a 447d9620 c4f1db63 43f1ec16 bea55dbe 3ee06ea4 3f39b9f0 bed78684 - -
        # the beam lasts too long
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 50 2 40 0 0 0
        fixed 50 2500 -2100 500 0 0 0 1 0 0 0
        set seed 8
        set loot 50
        ev 15
        run 10 100
        = 8 4d98f1b5 44454b0d c4e1050d 43ade30b beec2aaa 3f0da3e6 3f0b3ca1 bedc6518 - -
        run 10 100
        = 8 73b5b6ea 4447acc7 c4de27f3 43a1de74 bef178e4 3f1282c0 3f04d617 bed9b231 - -
        run 10 100
        = 8 c9f6a182 44485e61 c4dd526a 439e5e4a bef206a6 3f13062a 3f0423dc bed9644a - -
        run 10 100
        = 8 5de0f261 444898d7 c4dd0c20 439d3750 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 ccf17c9e 4448acd5 c4dcf417 439cd272 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 62cfc881 4448b3c0 c4dcebc3 439caf84 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 6b066337 4448b629 c4dce8df 439ca35e bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 3c7739c9 4448b701 c4dce7dd 439c9f22 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 b74ed4e7 4448b74b c4dce783 439c9da8 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 85583045 4448b766 c4dce763 439c9d24 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 f6ac3eef 4448b76f c4dce757 439c9cf6 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 f4ada11f 4448b76f c4dce756 439c9ce7 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 df415986 4448b76f c4dce756 439c9ce2 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 d790704e 4448b76f c4dce756 439c9ce2 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 8 d1941722 4448b76f c4dce756 439c9ce2 bef21330 3f1311cd 3f041404 bed95d56 - -
        run 10 100
        = 1 dd5f151c 446b0c90 c4f157f8 43e99b06 bebbed30 3ec82489 3f361bba bee8a158 - -
        run 10 100
        = 1 767d480f 4474a21f c4f5c091 43f9d6b2 beb05a0f 3eb5303c 3f3d974b bee9509b - -
        run 10 100
        = 1 feb20d9c 4479bbfe c4f72121 43fe8c8c beaf1465 3eb31f6e 3f3e5d2b bee959b8 - -
        # nothing for the beam
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        obj 50 2 40 0 0 0
        fixed 50 1190 -2100 500 0 0 0 1 0 0 0
        set loot 50
        ev 15
        run 3 17
        = 8 eb377c21 44377bd9 c4f47511 43e2a47b bec19dbe 3ec4f4a0 3f364a7a bee61944 - -
        set loot 52
        ev 15
        run 3 17
        = 8 ae16bdfd 4437c16d c4f6797f 43d345be bed403a6 3ecca4d2 3f2e0f45 bee8a765 - -
        obj 53 2 40 0 0 0
        fixed 53 2500 -2100 500 0 0 0 1 0 0 0
        set loot 53
        set attacked 1 53
        ev 15
        run 3 17
        = 8 40249437 4437fbe3 c4f82b65 43c65bdd bee3f4da 3ed3308b 3f264d73 beea6b83 - -
        set attacked 0 53
        set opt 15
        ev 15
        run 3 17
        = 8 d34ce734 44382da7 c4f99cbb 43bb5de2 bef1c1ce 3ed8c870 3f1f107e beeb93d3 - -
        ev 16
        run 3 17
        = 1 19876012 4438b52a c4f916bd 43bfd741 beeb88d7 3ed56319 3f227204 beebc0b5 - -
        # the whole way 1
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        bank 9 0.4
        obj 20 37 120 0 0 0
        fixed 20 52000 9000 -600 0 0 0 1 0 0 0
        obj 21 37 120 0 0 0
        fixed 21 31000 70000 800 0 0 0 1 0 0 0
        route 0 20
        set seed 5
        ev 2
        run 10 60
        = 2 209cc8e4 4480f183 c4ecfade 43a9e298 3dd3e190 3f29e07d 3f3d58c2 3d3250f0 - -
        run 10 60
        = 2 def7f308 4488e990 c4ebe7c9 4399d147 3e566666 3f32cfd6 3f298b72 3e305c90 - -
        ev 3
        run 3 60
        = 2 81afec03 448eeaac c4eb1886 438db60d 3e6c076d 3f36e6c8 3f20f33b 3e4fb390 - -
        ev 3
        line 9 1000 -2000 300 52000 9000 -600 3
        run 10 60
        = 2 1893228e 448eeaac c4eb1886 438db60d 3f0924af bee9f6e9 beebef78 3f0a4c70 - -
        run 10 60
        = 2 40db6597 448eeaac c4eb1886 438db60d 3f0a75e1 bee584c2 bee88779 3f0c46d5 - -
        run 10 60
        = 2 74fc00e1 448eeaac c4eb1886 438db60d 3f0add83 bee41f33 bee77321 3f0ce41c - -
        run 10 60
        = 2 1e4a5278 448eeaac c4eb1886 438db60d 3f0b0fd1 bee3704e bee6eb85 3f0d30bc - -
        run 10 60
        = 2 2d39dcd7 448eeaac c4eb1886 438db60d 3f0b2d87 bee30894 bee69afa 3f0d5e14 - -
        run 10 60
        = 2 841a2628 448eeaac c4eb1886 438db60d 3f0b4124 bee2c3eb bee6659b 3f0d7c0e - -
        run 10 60
        = 2 7ff34df1 448eeaac c4eb1886 438db60d 3f0b4f0f bee2931e bee63fa5 3f0d9157 - -
        run 10 60
        = 2 d02bef46 448eeaac c4eb1886 438db60d 3f0b5972 bee26ea6 bee62343 3f0da13c - -
        run 10 60
        = 2 a4e6e69f 448eeaac c4eb1886 438db60d 3f0b617e bee2525e bee60d3d 3f0dad8f - -
        run 10 60
        = 2 40951d9a 468f034f 44cc1303 42781f64 3f0ef9d1 bea61580 bec61065 3f287ebc - -
        run 10 60
        = 2 883d0d87 469cc1dc 44fb8177 41f7e078 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 60
        = 2 4a3fa0d9 46aa806a 451577f5 bd7bb000 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 10995e43 46b83ef7 452d2f30 c1f8dc28 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 60
        = 2 976f1627 46c5fd85 4544e66b c2789d3c 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 fc462b06 46d3bc12 455c9da5 c2ba6632 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 d03e640e 46e17aa0 457454df c2f87dc6 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 61bacf91 46ef392d 4586060d c31b4aac 3f0ef9d2 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 e8c50535 46fcf7bb 4591e1aa c33a5678 3f0ef9d2 bea61580 bec61063 3f287ebc - -
        run 10 60
        = 2 0e9c1236 47055b24 459dbd48 c3596240 3f0ef9d1 bea61580 bec61063 3f287ebc - -
        run 10 60
        = 2 1b4a8c69 470c3a6b 45a998e5 c3786e0d 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 60
        = 2 7e36165f 471319b2 45b57482 c38bbcea 3f0ef9d2 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 e934370a 4719f8f8 45c1501f c39b42d0 3f0ef9d1 bea6157f bec61065 3f287ebc - -
        run 10 60
        = 2 a990a9ee 4720d83f 45cd2bbd c3aac8b4 3f0ef9d1 bea61580 bec61063 3f287ebc - -
        run 10 60
        = 2 71f460b6 4727b786 45d90759 c3ba4e9a 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 60
        = 2 450eec04 472e96cd 45e4e2f7 c3c9d47e 3f0ef9d2 bea6157f bec61063 3f287ebc - -
        run 10 60
        = 2 8abfa772 47455a6e 460a0484 c40a2b64 3edf3ebc 3f0fdcd1 3f0e2b41 3edc9def - -
        run 10 60
        = 2 c4e111e4 47455a6e 460a0484 c40a2b64 3ed9f62e 3f115a20 3f104f0c 3ed865af - -
        run 10 60
        = 2 f3769d92 47455a6e 460a0484 c40a2b64 3e986a0f 3f1f6651 3f272357 3e9fd043 - -
        run 10 60
        = 2 c121c364 47455a6e 460a0484 c40a2b64 3f050812 beed10f4 bef49162 3f093dbd - -
        run 10 60
        = 2 d2a3a9bf 47455a6e 460a0484 c40a2b64 3f08a766 bee6d3a0 beec5752 3f0beb25 - -
        route 1 21
        line 9 52000 9000 -600 31000 70000 800 3
        run 10 60
        = 2 dcb1a9a8 47455a6e 460a0484 c40a2b64 3f3039e4 be1fb2fc be2046eb 3f30dd23 - -
        run 10 60
        = 2 2d0b6df9 47455a6e 460a0484 c40a2b64 3f35a58b bcf9d77b bcf7a6e1 3f340df6 - -
        run 10 60
        = 2 a5b550e1 47450662 465831b4 c3d354f3 3f20c9b4 3e4f8162 3e70f45d 3f36a80f - -
        run 10 60
        = 2 8d8c3f85 4742bc99 4672c7f9 c3bfce3f 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 4b3a065c 474072d0 4686af1f c3ac478c 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 34814959 473e2907 4693fa41 c398c0d8 3f20c9b5 3e4f8163 3e70f45b 3f36a80e - -
        run 10 60
        = 2 ec20604b 473bdf3e 46a14563 c3853a24 3f20c9b4 3e4f8162 3e70f45b 3f36a80f - -
        run 10 60
        = 2 1ff53196 47399575 46ae9086 c36366e0 3f20c9b4 3e4f8163 3e70f45d 3f36a80f - -
        run 10 60
        = 2 dc0fecf1 47374bab 46bbdba8 c33c5978 3f20c9b4 3e4f815f 3e70f458 3f36a810 - -
        run 10 60
        = 2 7882ac03 473501e3 46c926ca c3154c12 3f20c9b4 3e4f8164 3e70f45d 3f36a80f - -
        run 10 60
        = 2 a9a13bf0 4732b819 46d671ed c2dc7d54 3f20c9b4 3e4f8160 3e70f458 3f36a810 - -
        run 10 60
        = 2 768bbb89 47306e50 46e3bd0f c28e6284 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 3ebea644 472e2487 46f10831 c2008f6f 3f20c9b5 3e4f8161 3e70f45b 3f36a810 - -
        run 10 60
        = 2 65c9e8b5 472bdabe 46fe5353 40dd3188 3f20c9b4 3e4f8160 3e70f458 3f36a810 - -
        run 10 60
        = 2 b210e9c7 472990f5 4705cf3c 4237dbd1 3f20c9b5 3e4f8162 3e70f45b 3f36a80f - -
        run 10 60
        = 2 2f01ce02 4727472c 470c74cd 42aa08b8 3f20c9b4 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 e5b6115b 4724fd63 47131a5e 42f82388 3f20c9b5 3e4f8162 3e70f45b 3f36a80f - -
        run 10 60
        = 2 0a03990f 4722b39a 4719bfef 43231f2c 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 6313f30b 472069d1 47206580 434a2c90 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 519b84ae 471e2008 47270b11 437139f8 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 60
        = 2 a0fdd725 471bd63f 472db0a3 438c23b0 3f20c9b5 3e4f8163 3e70f45b 3f36a80e - -
        run 10 60
        = 2 0346a3e6 47198c76 47345634 439faa64 3f20c9b4 3e4f8162 3e70f45b 3f36a80f - -
        run 10 60
        = 2 50ee0f24 471742ad 473afbc5 43b33118 3f20c9b4 3e4f8164 3e70f45d 3f36a80f - -
        run 10 60
        = 2 bec78039 4714f8e4 4741a156 43c6b7cc 3f20c9b5 3e4f8164 3e70f45d 3f36a80f - -
        run 10 60
        = 2 13a7639b 4712af1b 474846e7 43da3e80 3f20c9b4 3e4f8164 3e70f45d 3f36a80f - -
        run 10 60
        = 2 4a605010 47106551 474eec78 43edc532 3f20c9b5 3e4f8160 3e70f457 3f36a810 - -
        run 10 60
        = 2 13289347 470e1b89 4755920a 4400a5f3 3f20c9b5 3e4f8168 3e70f45f 3f36a80f - -
        run 10 60
        = 2 118a0e34 470bd1bf 475c379b 440a694d 3f20c9b5 3e4f8160 3e70f458 3f36a810 - -
        run 10 60
        = 2 c0a1f486 470987f7 4762dd2c 44142ca7 3f20c9b5 3e4f8168 3e70f461 3f36a80e - -
        run 10 60
        = 2 15c761db 47073e2d 476982bd 441df001 3f20c9b4 3e4f815e 3e70f458 3f36a810 - -
        run 10 60
        = 2 fc1530c2 4704f465 4770284e 4427b35b 3f20c9b5 3e4f816a 3e70f462 3f36a80e - -
        run 10 60
        = 2 151aac84 46fbf59e 478112df 4436de46 be0170db 3f2f70d8 3f348e28 be0536df - -
        run 10 60
        = 2 ba2f5280 46fbf59e 478112df 4436de46 be14fa4f 3f2d4fa1 3f34927b be1b382b - -
        run 10 60
        = 2 89717f40 46fbf59e 478112df 4436de46 3f33aaf8 3d991e68 3d99af93 3f34554f - -
        run 10 60
        = 2 e26bda5d 46fbf59e 478112df 4436de46 3f344c60 3dd681d9 3dd386d9 3f31cb11 - -
        run 10 60
        = 2 6a4abcd8 46fbf59e 478112df 4436de46 3f345c2e 3de253e0 3dde7a4c 3f314ac6 - -
        run 10 60
        = 2 0db98913 46fbf59e 478112df 4436de46 3f346480 3de6c1ec 3de2883a 3f3116e6 - -
        ev 4
        run 10 60
        = 2 ad12db8c 46fbf59e 478112df 4436de46 3f3468de 3de930d0 3de4c12c 3f30fa44 - -
        run 10 60
        = 2 d48e0e6b 46fbf59e 478112df 4436de46 3f346b8e 3deaba80 3de62852 3f30e81d - -
        run 10 60
        = 2 99fbed06 46fbf59e 478112df 4436de46 3f346d60 3debc9e5 3de71fb7 3f30db93 - -
        run 10 60
        = 1 d9dd36ca 46da4264 47998236 448522f0 be4f3d5b 3f1c93dd 3f3a473e be712ede - -
        run 10 60
        = 1 90bc129e 46d5f718 479ca082 4489b787 be4f3d5b 3f1c93dd 3f3a473e be712ede - -
        route 1 20
        ev 2
        run 5 60
        = 2 49c83e94 46d5a665 479cde2a 4486b764 bf0eda17 3ec2c23f 3ee9f934 bf1430fc - -
        run 5 60
        = 2 488a75e0 46d581b9 479cfa30 44855a53 bf2d8686 3e2b8c98 3e58df5a bf2f0f54 - -
        run 10 60
        = 2 5f76bc5c 46d560eb 479d133f 4484221c bf35f0fa bcf5cec6 bc81f4cb bf33e209 - -
        run 10 60
        = 2 d7f78491 46d55357 479d1d9f 4483a0e6 bf354265 bdb55fb2 bdaa052f bf321691 - -
        ev 4
        run 5 60
        = 1 481ebcb0 46c57e60 47a896a7 449b495c be4f3d5a 3f1c93de 3f3a473d be712edd - -
        # the whole way 2
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        hides 1
        bank 9 0.4
        obj 20 37 320 0 0 0
        fixed 20 52000 9000 -600 0 0 0 1 0 0 0
        obj 21 37 320 0 0 0
        fixed 21 31000 70000 800 0 0 0 1 0 0 0
        route 1 20
        set seed 8
        ev 2
        run 10 90
        = 2 7db3a7b7 44868056 c4ec3ab5 439eb4f5 3e4336b4 3f2f72c5 3f2ff6ce 3e162218 seen.9 -
        run 10 90
        = 2 f55b84d2 448c342e c4eb75d2 43933673 3e7537c0 3f342852 3f22a10b 3e566533 - -
        ev 3
        run 3 90
        = 2 cf3716ec 448eeaa2 c4eb182a 438dbeb3 3e6bf7d9 3f36de79 3f20fd65 3e4fbc65 - -
        ev 3
        line 9 1000 -2000 300 52000 9000 -600 4
        run 10 90
        = 2 d724fecb 448eeaa2 c4eb182a 438dbeb3 3f0a757a bee5844a bee8882b 3f0c4722 - -
        run 10 90
        = 2 06ec5131 448eeaa2 c4eb182a 438dbeb3 3f0b0f9e bee37012 bee6ebdd 3f0d30e1 - -
        run 10 90
        = 2 d0b2e92f 448eeaa2 c4eb182a 438dbeb3 3f0b4104 bee2c3c6 bee665d4 3f0d7c26 - -
        run 10 90
        = 2 daf86e1d 448eeaa2 c4eb182a 438dbeb3 3f0b595a bee26e8b bee6236e 3f0da14f - -
        run 10 90
        = 2 afe09eac 448eeaa2 c4eb182a 438dbeb3 3f0b67d7 bee23bb4 bee5fbc9 3f0db773 - -
        run 10 90
        = 2 a29b82bf 448eeaa2 c4eb182a 438dbeb3 3f0b7174 bee219ef bee5e171 3f0dc626 - -
        run 10 90
        = 2 0613d313 46c5fd85 4544e66b c2789d3c 3f0ef9d1 bea6157f bec61063 3f287ebc hidden.9 -
        run 10 90
        = 2 7a44a659 46e17aa0 457454df c2f87dc6 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 90
        = 2 bcfaa085 46fcf7bb 4591e1ab c33a5678 3f0ef9d2 bea61580 bec61063 3f287ebc - -
        run 10 90
        = 2 062f120e 470c3a6b 45a998e5 c3786e0d 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 90
        = 2 3ba18692 4719f8f8 45c1501f c39b42d0 3f0ef9d1 bea6157f bec61065 3f287ebc - -
        run 10 90
        = 2 40f65a7f 4727b786 45d90759 c3ba4e9a 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 90
        = 2 1c66346a 47398f4a 45f816a7 c3f5c995 3ef0bb2c 3f04d1e2 3f076f8e 3ef578ea seen.9 -
        run 10 90
        = 2 78d29586 47398f4a 45f816a7 c3f5c995 3f0ca100 bedc0995 bee21445 3f107d83 - -
        run 10 90
        = 2 7821475b 47398f4a 45f816a7 c3f5c995 3f0c1d97 bedef684 bee3d480 3f0f2c9c - -
        run 10 90
        = 2 36cf1e77 47398f4a 45f816a7 c3f5c995 3f0bf138 bedfdaaf bee46283 3f0ec64a - -
        ev 4
        run 10 90
        = 2 b2315c04 47398f4a 45f816a7 c3f5c995 3f0bdc26 bee0465e bee4a54d 3f0e95ef - -
        run 10 90
        = 2 acb427a3 47398f4a 45f816a7 c3f5c995 3f0bcfd7 bee0850e bee4cc21 3f0e79c1 - -
        run 10 90
        = 1 d7dae5c8 4784187c 4642df43 c44a4b71 3eab054e 3f113cad 3f268ccb 3ec1d13f hidden.9 -
        run 10 90
        = 1 67519843 478af6bc 464eb91a c459cf04 3eab054e 3f113cad 3f268ccb 3ec1d13f - -
        run 10 90
        = 1 4666861b 4791d603 465a94b8 c46954e9 3eab054e 3f113cad 3f268ccb 3ec1d13f - -
        route 1 20
        ev 2
        run 5 90
        = 2 c6efc3f3 47925b13 465b650c c479d9fa be73f5e0 3f2873c2 3f2f2bf3 be51f33f seen.9 -
        run 5 90
        = 2 9cd73252 47927ea5 465b9cc0 c47e44af bee33fab 3f0c6670 3f0f8830 beddeaf0 - -
        run 10 90
        = 2 4b8eb870 4792965d 465bc1e1 c4809b3b bf07f5ee 3eec0c7d 3eef61a3 bf091859 - -
        run 10 90
        = 2 e1b32607 4792a1bc 465bd3af c4814ff3 3f0b58bd bee2e6bb bee63ef9 3f0d6694 - -
        ev 4
        run 5 90
        = 1 6c4aab62 47a9f08b 468215f4 c48fe387 3eab054d 3f113cad 3f268ccb 3ec1d13f hidden.9 -
        # the whole way 3
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        hides 1
        bank 9 0.4
        obj 20 37 520 0 0 0
        fixed 20 52000 9000 -600 0 0 0 1 0 0 0
        obj 21 37 520 0 0 0
        fixed 21 31000 70000 800 0 0 0 1 0 0 0
        route 0 20
        set seed 21
        ev 2
        run 10 45
        = 2 53716816 447900ce c4ed92f6 43b2f4a6 3d04f817 3f22d0ba 3f452169 bd1e1e48 seen.9 -
        run 10 45
        = 2 8bedca1e 4485b733 c4ec548e 43a068de 3e2b2489 3f30725c 3f31c25f 3df99e37 - -
        ev 3
        run 3 45
        = 2 b1b00d73 448eea78 c4eb16a1 438de42e 3e6bb49a 3f36ba68 3f21295f 3e4fe2e2 - -
        ev 3
        line 9 1000 -2000 300 52000 9000 -600 5
        run 10 45
        = 2 81563a8d 448eea78 c4eb16a1 438de42e 3f09ad0a bee81f43 beea90e0 3f0b201a - -
        run 10 45
        = 2 332b4542 448eea78 c4eb16a1 438de42e 3f0ab2da bee4aafc bee7e3c3 3f0ca720 - -
        run 10 45
        = 2 c7ee6490 448eea78 c4eb16a1 438de42e 3f0b04b5 bee391c7 bee7086f 3f0d225b - -
        run 10 45
        = 2 492a46e2 448eea78 c4eb16a1 438de42e 3f0b2cb0 bee3079c bee69c66 3f0d5eb5 - -
        run 10 45
        = 2 4ea2724c 448eea78 c4eb16a1 438de42e 3f0b4462 bee2b57a bee65c19 3f0d8286 - -
        run 10 45
        = 2 af2dcafb 448eea78 c4eb16a1 438de42e 3f0b540c bee27f06 bee63170 3f0d9a3d - -
        run 10 45
        = 2 c58914d5 448eea78 c4eb16a1 438de42e 3f0b5f2f bee25847 bee61314 3f0dab1a - -
        run 10 45
        = 2 56c95b80 448eea78 c4eb16a1 438de42e 3f0b6780 bee23b51 bee5fc5b 3f0db7b4 - -
        run 10 45
        = 2 3d1ec976 448eea78 c4eb16a1 438de42e 3f0b6df3 bee224d2 bee5eabb 3f0dc17b - -
        run 10 45
        = 2 ee043023 448eea78 c4eb16a1 438de42e 3f0b731a bee212e3 bee5dca5 3f0dc949 - -
        run 10 45
        = 2 b29e9278 448eea78 c4eb16a1 438de42e 3f0b774f bee20437 bee5d121 3f0dcfa9 - -
        run 10 45
        = 2 7c9c41ba 448eea78 c4eb16a1 438de42e 3f0b7acd bee1f7ff bee5c78c 3f0dd4f8 - -
        run 10 45
        = 2 93bfbe9d 448eea78 c4eb16a1 438de42e 3f0b7dc3 bee1edac bee5bf71 3f0dd974 - -
        run 10 45
        = 2 bacf672f 46f61875 458bf3dc c32ad095 3f0ef9d2 bea6157f bec61064 3f287ebd hidden.9 -
        run 10 45
        = 2 79b1a6dd 4703a353 459ac661 c3519f51 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 45
        = 2 29f05e42 470c3a6b 45a998e5 c3786e0d 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 45
        = 2 12c1a022 4714d184 45b86b6a c38f9e64 3f0ef9d1 bea6157f bec61063 3f287ebc - -
        run 10 45
        = 2 75d83f46 471d689c 45c73def c3a305c2 3f0ef9d1 bea6157f bec61064 3f287ebb - -
        run 10 45
        = 2 51695ca8 4725ffb5 45d61073 c3b66d22 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 45
        = 2 88e358e0 472e96cd 45e4e2f7 c3c9d480 3f0ef9d2 bea6157f bec61063 3f287ebc - -
        run 10 45
        = 2 d074f34a 47372de6 45f3b57b c3dd3bde 3f0ef9d2 bea6157d bec61062 3f287ebe - -
        run 10 45
        = 2 f0debb92 473fc4fe 46014400 c3f0a33c 3f0ef9d2 bea6157f bec61064 3f287ebd - -
        run 10 45
        = 2 b863f450 47485c17 4608ad42 c402054c 3f0ef9d6 bea6156d bec61051 3f287ec2 - -
        run 10 45
        = 2 f18f19e0 475333aa 461527db c40e72a0 3eab0550 3f113cab 3f268cc8 3ec1d141 - -
        run 10 45
        = 2 b1f65b1d 474dd6fc 460c9de8 c42057a1 3f0eb964 bedc3e73 bede129e 3f0fe8c7 seen.9 -
        route 1 21
        line 9 52000 9000 -600 31000 70000 800 5
        run 10 45
        = 2 bee91a40 474dd6fc 460c9de8 c42057a1 3f303f6f 3e562ea4 3e4eb6e4 3f2a1a47 - -
        run 10 45
        = 2 7f6c1386 474dd6fc 460c9de8 c42057a1 3f329eb4 3e2ac0eb 3e25d349 3f2d76f5 - -
        run 10 45
        = 2 0b92ea4e 474dd6fc 460c9de8 c42057a1 3f334f4e 3e1acbda 3e16afa1 3f2e8c76 - -
        run 10 45
        = 2 1647d520 474dd6fc 460c9de8 c42057a1 3f33a102 3e128c36 3e0ed597 3f2f13cd - -
        run 10 45
        = 2 d116540d 474dd6fc 460c9de8 c42057a1 3f33cfae 3e0d83b7 3e0a08cf 3f2f63ac - -
        run 10 45
        = 2 bbe8cb44 474dd6fc 460c9de8 c42057a1 3f33edc3 3e0a1fe0 3e06cc31 3f2f984f - -
        run 10 45
        = 2 453c9a98 474dd6fc 460c9de8 c42057a1 3f3402b9 3e07afbb 3e0477c4 3f2fbd98 - -
        run 10 45
        = 2 8f3dc8ea 474dd6fc 460c9de8 c42057a1 3f341227 3e05d957 3e02b5fb 3f2fd95f - -
        run 10 45
        = 2 88276a1e 473225a7 46d9c4b5 c2c8f6a0 3f20c9b5 3e4f8163 3e70f45b 3f36a810 hidden.9 -
        run 10 45
        = 2 fe43a280 472f496c 46ea62a0 c24eaa38 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 45
        = 2 742e375e 472c6d30 46fb008a c03672f0 3f20c9b5 3e4f8161 3e70f45b 3f36a810 - -
        run 10 45
        = 2 c1743065 472990f5 4705cf3b 4237dbd1 3f20c9b5 3e4f8162 3e70f45a 3f36a80f - -
        run 10 45
        = 2 3d00a688 4726b4ba 470e1e30 42bd8f68 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 45
        = 2 46ff1feb 4723d87f 47166d26 430f9878 3f20c9b4 3e4f8162 3e70f45b 3f36a80f - -
        run 10 45
        = 2 2697f167 4720fc43 471ebc1c 43406938 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 45
        = 2 c9427574 471e2008 47270b11 437139f8 3f20c9b5 3e4f8163 3e70f45b 3f36a810 - -
        run 10 45
        = 2 0444fa7e 471b43cd 472f5a06 4391055e 3f20c9b4 3e4f8162 3e70f45d 3f36a80f - -
        run 10 45
        = 2 912ff0fc 47186791 4737a8fc 43a96dbe 3f20c9b4 3e4f815f 3e70f458 3f36a810 - -
        run 10 45
        = 2 e2f9e62b 47158b56 473ff7f1 43c1d61e 3f20c9b3 3e4f815f 3e70f458 3f36a810 - -
        run 10 45
        = 2 525b7c80 4712af1b 474846e7 43da3e80 3f20c9b4 3e4f8164 3e70f45d 3f36a80f - -
        run 10 45
        = 2 e74a0a1b 470fd2df 475095dc 43f2a6de 3f20c9b4 3e4f815f 3e70f458 3f36a810 - -
        run 10 45
        = 2 a0606c22 470cf6a4 4758e4d1 440587a1 3f20c9b4 3e4f815f 3e70f457 3f36a811 - -
        run 10 45
        = 2 009924d6 470a1a69 476133c7 4411bbd1 3f20c9b4 3e4f8163 3e70f45d 3f36a80f - -
        run 10 45
        = 2 d6092b85 4700eb89 4779945f 44245308 bdfd02f7 3f3051f8 3f340320 be01279d seen.9 -
        run 10 45
        = 2 a11fde26 4700eb89 4779945f 44245308 be089c8f 3f2ff5d0 3f336dcb be0b4df7 - -
        run 10 45
        = 2 cd933397 4700eb89 4779945f 44245308 3f37906f 3d0e62bc 3d0a1340 3f3201cf - -
        run 10 45
        = 2 170eff10 4700eb89 4779945f 44245308 3f351cae 3dd78dcb 3dd29d2b 3f30f61f - -
        run 10 45
        = 2 814c94cc 4700eb89 4779945f 44245308 3f34d27f 3de37f86 3dde6f65 3f30cc4d - -
        run 10 45
        = 2 035d7ade 4700eb89 4779945f 44245308 3f34b3d2 3de85fb3 3de3427f 3f30b9bf - -
        run 10 45
        = 2 1a586385 4700eb89 4779945f 44245308 3f34a565 3dea926a 3de5709c 3f30b19e - -
        ev 4
        run 10 45
        = 2 d20d943b 4700eb89 4779945f 44245308 3f349c7a 3debebb5 3de6c727 3f30ac94 - -
        run 10 45
        = 2 fd3e403d 4700eb89 4779945f 44245308 3f34966d 3decd525 3de7aec3 3f30a926 - -
        run 10 45
        = 2 1ab7fbf7 4700eb89 4779945f 44245308 3f34920c 3ded7d83 3de855d6 3f30a6aa - -
        run 10 45
        = 2 24354149 4700eb89 4779945f 44245308 3f348ebc 3dedfcb0 3de8d40c 3f30a4c7 - -
        run 10 45
        = 1 f96f2ea9 46cdce67 47a28d4c 44926b76 be4f3d5e 3f1c93dd 3f3a473e be712ee2 hidden.9 -
        route 1 20
        ev 2
        run 5 45
        = 2 5ff9375b 46cd9185 47a2bc11 44901c35 beffb8a3 3ee1f505 3f077f71 bf0666e3 seen.9 -
        run 5 45
        = 2 c6a998e1 46cd7034 47a2d5a8 448ed8ae bf237ac0 3e842926 3ea31cc0 bf26b5ec - -
        run 10 45
        = 2 23d19fe7 46cd4dca 47a2f018 448d8a74 bf34f31d 3d16914a 3d807466 bf34214a - -
        run 10 45
        = 2 86d6d1e6 46cd3d37 47a2fcd3 448ce985 bf35d68c bd5f4cb5 bd2ffb38 bf33518c - -
        ev 4
        run 5 45
        = 1 bc4116bf 46b9c8c8 47b11779 44a7c6cb be4f3d5d 3f1c93de 3f3a473d be712ee1 hidden.9 -
        # left while it is behind the ship
        obj 9 1 30 1.5 -2.25 0.75
        fixed 9 1000 -2000 300 0.1 0.2 -0.3 0.92736185 1.5 -0.25 0.125
        chase 0.3 4.5 0.2 0.05 1
        run 10 17
        = 1 b6a4c8b6 443727b9 c4f204b2 43f53995 beaeed21 3eb2dfb8 3f3e74dd bee95aaf - -
        pic 9 ship 0 0 0 0 0 0 1
        hides 1
        obj 60 37 60 0 0 0
        fixed 60 160000 3000 100 0 0 0 1 0 0 0
        route 1 60
        set seed 5
        ev 2
        run 10 90
        = 2 486098f8 4488c81c c4eed02f 439f5a77 3e7cf6b8 3f29e555 3f2d5a4e 3e4cc694 seen.9 -
        run 10 90
        = 2 6eeb7216 448ea719 c4ee659c 43943354 3e9bce12 3f2c98d2 3f1dc81c 3e8a4f7a - -
        ev 3
        line 9 1000 -2000 300 160000 3000 100 3
        run 10 100
        = 2 a40e6f08 44916fec c4ee3313 438ee937 bf0032fb 3f004dbe 3eff99ac beff645b - -
        run 10 100
        = 2 ce3563d1 44916fec c4ee3313 438ee937 3f01161a befe2297 befdd055 3f00ec54 - -
        run 10 100
        = 2 caa3cc9a 44916fec c4ee3313 438ee937 3f015e60 befd56c0 befd3c3f 3f0150d7 - -
        run 10 100
        = 2 11f2fa25 44916fec c4ee3313 438ee937 3f0181e4 befcf220 befcf2fe 3f018257 - -
        run 10 100
        = 2 d66fd9d1 44916fec c4ee3313 438ee937 3f019702 befcb625 befcc74b 3f019fce - -
        run 10 100
        = 2 a2f33d73 44916fec c4ee3313 438ee937 3f01a501 befc8e56 befcaa44 3f01b359 - -
        run 10 100
        = 2 e57cb7b9 46a959d9 c4b4f295 43aa85e7 3f07d4d7 bec1b908 bee197fa 3f1e0d6b hidden.9 -
        run 10 100
        = 2 965bee9a 46c0c6e1 c4a92935 43a8a31f 3f07d4d7 bec1b908 bee197fb 3f1e0d6c - -
        ev 25
        run 3 100
        = 1 531cbce6 46c4f146 c4a710a7 43a84d46 3f07d4d7 bec1b907 bee197fa 3f1e0d6c seen.9,hidden.9 -
        run 10 100
        = 1 9a3acb98 46dbb777 c49b9b3a 43a677ec 3f07d4d7 bec1b907 bee197fa 3f1e0d6c - -
        """;
}
