# Upgrader v0.5.0-beta.1 — Economy analysis

All amounts are game points. Models use the approved probabilities without hidden fees and assume that every allowed output prefab is registered. Seasonal or conditional assets may be unavailable on a real server.

## Exact expectation without bonuses

Fine uses probability 0.5. Very Fine uses min(1, input / target), evaluated across every discrete 0.01 multiplier in the seven weighted bands. On failure, the conditional Burnout mean is the mean eligible item price or zero if no item qualifies. Independent Jackpot probability is 0.001, replacing the eventual result with the single highest-value item.

| Input | Fine, expected return % | Very Fine, expected return % |
| ---: | ---: | ---: |
| 10 | 199.90 | 199.90 |
| 150 | 109.23 | 108.83 |
| 500 | 105.09 | 104.68 |
| 1000 | 93.86 | 103.34 |
| 4000 | 102.20 | 101.76 |
| 10000 | 102.54 | 101.85 |

## Monte Carlo

720,000 attempts through the real C# UpgradeEconomy. Each combination of input price, setting and modifier uses 10,000 independent attempts. Seeds are defined in UpgraderTests. Gross means returned value relative to input. Net subtracts 900 for a spent insurance, 790 for spent Lucky Coin and 10000 for spent Midas Touch. Negative net indicates bonus consumption worth more than the output. Midas cost is counted only for actual multiplier ≤5.

| Input | Setting | Modifier | Gross % | Net % | Jackpots | Burnouts | Insured |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| Coin | Fine | none | 199.92 | 199.92 | 10 | 0 | 0 |
| Coin | Fine | insurance | 260.21 | -4201.09 | 11 | 0 | 4957 |
| Coin | Fine | lucky | 252.16 | -7647.84 | 13 | 0 | 0 |
| Coin | Fine | midas | 289.82 | -99710.18 | 9 | 0 | 0 |
| Coin | Fine | no_jackpot | 99.92 | 99.92 | 0 | 0 | 0 |
| Coin | Fine | no_burnout | 200.46 | 200.46 | 10 | 0 | 0 |
| Coin | VeryFine | none | 222.49 | 222.49 | 12 | 0 | 0 |
| Coin | VeryFine | insurance | 264.85 | -2998.55 | 13 | 0 | 3626 |
| Coin | VeryFine | lucky | 231.17 | -7668.84 | 10 | 0 | 0 |
| Coin | VeryFine | midas | 281.17 | -90508.83 | 11 | 0 | 0 |
| Coin | VeryFine | no_jackpot | 100.48 | 100.48 | 0 | 0 | 0 |
| Coin | VeryFine | no_burnout | 189.15 | 189.15 | 9 | 0 | 0 |
| GunCOM15 | Fine | none | 107.55 | 107.55 | 8 | 1014 | 0 |
| GunCOM15 | Fine | insurance | 159.66 | -136.68 | 14 | 0 | 4939 |
| GunCOM15 | Fine | lucky | 132.50 | -394.17 | 16 | 739 | 0 |
| GunCOM15 | Fine | midas | 205.82 | -6460.85 | 9 | 0 | 0 |
| GunCOM15 | Fine | no_jackpot | 103.38 | 103.38 | 0 | 1005 | 0 |
| GunCOM15 | Fine | no_burnout | 108.94 | 108.94 | 12 | 0 | 0 |
| GunCOM15 | VeryFine | none | 107.78 | 107.78 | 7 | 858 | 0 |
| GunCOM15 | VeryFine | insurance | 147.48 | -105.06 | 8 | 0 | 4209 |
| GunCOM15 | VeryFine | lucky | 133.33 | -393.34 | 8 | 666 | 0 |
| GunCOM15 | VeryFine | midas | 189.56 | -5801.77 | 10 | 175 | 0 |
| GunCOM15 | VeryFine | no_jackpot | 102.51 | 102.51 | 0 | 819 | 0 |
| GunCOM15 | VeryFine | no_burnout | 111.29 | 111.29 | 16 | 0 | 0 |
| GunAK | Fine | none | 105.08 | 105.08 | 11 | 1051 | 0 |
| GunAK | Fine | insurance | 151.33 | 58.22 | 17 | 0 | 5173 |
| GunAK | Fine | lucky | 125.65 | -32.35 | 10 | 760 | 0 |
| GunAK | Fine | midas | 201.26 | -1798.74 | 7 | 0 | 0 |
| GunAK | Fine | no_jackpot | 103.09 | 103.09 | 0 | 1017 | 0 |
| GunAK | Fine | no_burnout | 104.10 | 104.10 | 9 | 0 | 0 |
| GunAK | VeryFine | none | 105.62 | 105.62 | 13 | 844 | 0 |
| GunAK | VeryFine | insurance | 145.57 | 66.86 | 11 | 0 | 4373 |
| GunAK | VeryFine | lucky | 134.32 | -23.68 | 14 | 709 | 0 |
| GunAK | VeryFine | midas | 182.99 | -1621.21 | 3 | 209 | 0 |
| GunAK | VeryFine | no_jackpot | 104.42 | 104.42 | 0 | 878 | 0 |
| GunAK | VeryFine | no_burnout | 101.70 | 101.70 | 10 | 0 | 0 |
| KeycardO5 | Fine | none | 94.99 | 94.99 | 10 | 938 | 0 |
| KeycardO5 | Fine | insurance | 140.52 | 95.56 | 6 | 0 | 4996 |
| KeycardO5 | Fine | lucky | 111.36 | 32.36 | 13 | 785 | 0 |
| KeycardO5 | Fine | midas | 181.31 | -818.69 | 16 | 0 | 0 |
| KeycardO5 | Fine | no_jackpot | 92.47 | 92.47 | 0 | 1043 | 0 |
| KeycardO5 | Fine | no_burnout | 91.28 | 91.28 | 9 | 0 | 0 |
| KeycardO5 | VeryFine | none | 104.23 | 104.23 | 9 | 833 | 0 |
| KeycardO5 | VeryFine | insurance | 141.91 | 104.52 | 8 | 0 | 4155 |
| KeycardO5 | VeryFine | lucky | 129.19 | 50.19 | 17 | 601 | 0 |
| KeycardO5 | VeryFine | midas | 186.35 | -734.05 | 14 | 127 | 0 |
| KeycardO5 | VeryFine | no_jackpot | 101.03 | 101.03 | 0 | 864 | 0 |
| KeycardO5 | VeryFine | no_burnout | 101.71 | 101.71 | 12 | 0 | 0 |
| Jailbird | Fine | none | 102.39 | 102.39 | 5 | 968 | 0 |
| Jailbird | Fine | insurance | 149.74 | 138.41 | 15 | 0 | 5034 |
| Jailbird | Fine | lucky | 122.24 | 102.49 | 10 | 792 | 0 |
| Jailbird | Fine | midas | 200.02 | -49.98 | 4 | 0 | 0 |
| Jailbird | Fine | no_jackpot | 102.31 | 102.31 | 0 | 1010 | 0 |
| Jailbird | Fine | no_burnout | 102.25 | 102.25 | 6 | 0 | 0 |
| Jailbird | VeryFine | none | 102.18 | 102.18 | 12 | 842 | 0 |
| Jailbird | VeryFine | insurance | 139.35 | 130.52 | 10 | 0 | 3927 |
| Jailbird | VeryFine | lucky | 120.86 | 101.11 | 6 | 615 | 0 |
| Jailbird | VeryFine | midas | 214.61 | -35.39 | 13 | 0 | 0 |
| Jailbird | VeryFine | no_jackpot | 101.89 | 101.89 | 0 | 819 | 0 |
| Jailbird | VeryFine | no_burnout | 98.81 | 98.81 | 8 | 0 | 0 |
| midas_touch | Fine | none | 102.17 | 102.17 | 7 | 1005 | 0 |
| midas_touch | Fine | insurance | 149.85 | 145.34 | 9 | 0 | 5006 |
| midas_touch | Fine | lucky | 123.15 | 115.25 | 7 | 817 | 0 |
| midas_touch | Fine | midas | 199.91 | 99.91 | 9 | 0 | 0 |
| midas_touch | Fine | no_jackpot | 102.02 | 102.02 | 0 | 949 | 0 |
| midas_touch | Fine | no_burnout | 99.42 | 99.42 | 10 | 0 | 0 |
| midas_touch | VeryFine | none | 102.69 | 102.69 | 10 | 752 | 0 |
| midas_touch | VeryFine | insurance | 135.85 | 132.57 | 11 | 0 | 3653 |
| midas_touch | VeryFine | lucky | 118.27 | 110.37 | 8 | 517 | 0 |
| midas_touch | VeryFine | midas | 165.54 | 65.54 | 5 | 0 | 0 |
| midas_touch | VeryFine | no_jackpot | 100.81 | 100.81 | 0 | 739 | 0 |
| midas_touch | VeryFine | no_burnout | 99.89 | 99.89 | 11 | 0 | 0 |

## Conclusions

- Jackpot adds almost 10 points to expected return and therefore has a particularly strong impact on cheap inputs. Rare large wins increase sampling variance for Coin.
- Burnout increases expected return. Coin has no eligible Burnout output.
- Insurance is most attractive for expensive inputs. A failed exchange consumes 900 points even when the input is retained.
- Lucky Coin adds 10 percentage points capped at 100%. Its 790-point cost makes it inefficient on cheap items.
- Midas guarantees an eligible exchange but costs 10000 points. Mystic still draws a random target. The cost prevents guaranteed infinite profit.
- Rough gives at most two strictly cheaper items with a combined value at most the input. Repeated breaking is finite. Coarse decreases value and 1:1 never increases it.
- The default maximum single item is 10000. At most two outputs total 20000, and Jackpot returns 10000. A roll may request a higher target but output is limited by the catalog.
- Positive expected return in some combinations creates an inflation risk. It does not guarantee profit. Prices and approved odds have been preserved. Test the economy in extended live rounds.
