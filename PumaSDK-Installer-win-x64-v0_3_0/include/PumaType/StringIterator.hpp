// PumaType.StringIterator : Defines a UTF-8 code point iterator for the Puma programming language.
//
// Puma standard library for the Puma programming language
//   as defined in the document "The Puma Programming Language Specification"
//   available at https://github.com/ThePumaProgrammingLanguage
//
// Copyright © 2024-2026 by Darryl Anthony Burchfield
//
//   Licensed under the Apache License, Version 2.0 (the "License") WITH LLVM-exception;
//   you may not use this file except in compliance with the License.
//   You may obtain a copy of the License at
//       http://www.apache.org/licenses/LICENSE-2.0
//
//   Unless required by applicable law or agreed to in writing, software
//   distributed under the License is distributed on an "AS IS" BASIS,
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//   See the License for the specific language governing permissions and
//   limitations under the License.
#ifndef PUMA_TYPE_STRING_ITERATOR_HPP
#define PUMA_TYPE_STRING_ITERATOR_HPP

#pragma once

#include "Character.hpp"
#include <cstddef>
#include <cstdint>
#include <iterator>

namespace PumaType
{
	class StringIterator
	{
	public:
		using iterator_category = std::forward_iterator_tag;
		using value_type = Character;
		using difference_type = std::ptrdiff_t;
		using pointer = const Character*;
		using reference = Character;

		StringIterator() = default;
		StringIterator(const uint8_t* cur, const uint8_t* end) noexcept;

		Character operator*() const noexcept;
		StringIterator& operator++() noexcept;
		StringIterator operator++(int) noexcept;
		bool operator==(const StringIterator& other) const noexcept;
		bool operator!=(const StringIterator& other) const noexcept;

	private:
		const uint8_t* cur_ = nullptr;
		const uint8_t* end_ = nullptr;

		struct Decoded
		{
			Character character;
			std::ptrdiff_t size;
		};

		static Decoded decode_at(const uint8_t* p, const uint8_t* end) noexcept;
	};
}

#endif // PUMA_TYPE_STRING_ITERATOR_HPP
