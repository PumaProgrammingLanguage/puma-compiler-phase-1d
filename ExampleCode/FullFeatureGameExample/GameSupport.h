#pragma once

#include <array>
#include <cctype>
#include <iostream>
#include <string>

inline int ReadGameCommand()
{
	std::string input;
	if (!std::getline(std::cin, input))
		return -1;

	const auto first = input.find_first_not_of(" \t\r");
	if (first == std::string::npos)
		return 0;
	const auto last = input.find_last_not_of(" \t\r");
	input = input.substr(first, last - first + 1);
	for (char& ch : input)
		ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));

	if (input == "attack" || input == "a" || input == "1") return 1;
	if (input == "guard" || input == "g" || input == "2") return 2;
	if (input == "potion" || input == "p" || input == "3") return 3;
	if (input == "rules" || input == "r" || input == "4") return 4;
	if (input == "quit" || input == "q" || input == "5") return 5;
	if (input == "map" || input == "m" || input == "6") return 6;
	if (input == "journal" || input == "j" || input == "7") return 7;
	if (input == "log" || input == "l" || input == "8") return 8;
	return 0;
}

inline std::array<int, 3> GuardianRewards()
{
	return {100, 200, 300};
}
