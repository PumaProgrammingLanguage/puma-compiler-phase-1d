#ifndef PUMA_TYPE_UTF8_CHAR_HPP
#define PUMA_TYPE_UTF8_CHAR_HPP

#pragma once

#include <array>
#include <compare>
#include <cstddef>
#include <cstdint>
#include <iterator>
#include <ostream>
#include <string_view>

namespace PumaType
{
	inline constexpr std::array<std::uint8_t, 32> utf8char_size_table = {
		1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 1, 1, 1, 1, 1, 1, 1,
		2, 2, 2, 2,
		3, 3,
		4,
		1
	};

	namespace detail
	{
		struct Utf8DecodeResult
		{
			std::size_t consumed;
			bool valid;
		};

		template<typename Byte>
		constexpr Utf8DecodeResult decodeUtf8(const Byte* cur, const Byte* end) noexcept
		{
			if (cur == end) return { 0, false };
			const auto first = static_cast<unsigned char>(cur[0]);
			if (first < 0x80) return { 1, true };
			std::size_t size = 0;
			if (first >= 0xC2 && first <= 0xDF) size = 2;
			else if (first >= 0xE0 && first <= 0xEF) size = 3;
			else if (first >= 0xF0 && first <= 0xF4) size = 4;
			else return { 1, false };
			const std::size_t available = static_cast<std::size_t>(end - cur);
			if (available == 1) return { 1, false };
			const auto second = static_cast<unsigned char>(cur[1]);
			if (second < 0x80 || second > 0xBF ||
				(first == 0xE0 && second < 0xA0) ||
				(first == 0xED && second > 0x9F) ||
				(first == 0xF0 && second < 0x90) ||
				(first == 0xF4 && second > 0x8F)) return { 1, false };
			for (std::size_t i = 2; i < size; ++i) {
				if (i == available) return { i, false };
				const auto byte = static_cast<unsigned char>(cur[i]);
				if (byte < 0x80 || byte > 0xBF) return { i, false };
			}
			return { size, true };
		}
	}

	struct Utf8Char
	{
		char bytes[4] = { 0, 0, 0, 0 };
		// Retained for compatibility with manually constructed values.
		bool truncated = false;

		constexpr std::size_t size() const noexcept
		{
			return truncated ? 1
				: utf8char_size_table[static_cast<unsigned char>(bytes[0]) >> 3];
		}

		constexpr std::size_t length() const noexcept
		{
			return bytes[0] == '\0' ? 0 : 1;
		}

		constexpr const char* data() const noexcept { return bytes; }
		constexpr std::string_view view() const noexcept { return { bytes, size() }; }

		friend constexpr bool operator==(const Utf8Char& a, const Utf8Char& b) noexcept
		{
			return a.view() == b.view();
		}

		friend constexpr auto operator<=>(const Utf8Char& a, const Utf8Char& b) noexcept
		{
			return a.view() <=> b.view();
		}

		friend constexpr bool operator==(const Utf8Char& ch, std::string_view sv) noexcept
		{
			return ch.view() == sv;
		}

		friend constexpr auto operator<=>(const Utf8Char& ch, std::string_view sv) noexcept
		{
			return ch.view() <=> sv;
		}

		friend std::ostream& operator<<(std::ostream& os, const Utf8Char& ch)
		{
			return os.write(ch.data(), static_cast<std::streamsize>(ch.size()));
		}
	};

	class Utf8CharIterator
	{
	public:
		using iterator_category = std::forward_iterator_tag;
		using value_type = Utf8Char;
		using difference_type = std::ptrdiff_t;
		using pointer = const Utf8Char*;
		using reference = Utf8Char;

		Utf8CharIterator() = default;
		constexpr Utf8CharIterator(const char* cur, const char* end) noexcept : cur_(cur), end_(end) {}

		constexpr Utf8Char operator*() const noexcept
		{
			Utf8Char out{};
			if (cur_ == end_) return out;

			const auto decoded = detail::decodeUtf8(cur_, end_);
			if (!decoded.valid) return Utf8Char{ { '\xEF', '\xBF', '\xBD', 0 } };
			for (std::size_t i = 0; i < decoded.consumed; ++i)
				out.bytes[i] = cur_[i];
			return out;
		}

		constexpr Utf8CharIterator& operator++() noexcept
		{
			if (cur_ != end_) cur_ += next_size();
			return *this;
		}

		constexpr Utf8CharIterator operator++(int) noexcept
		{
			Utf8CharIterator tmp = *this;
			++(*this);
			return tmp;
		}

		friend constexpr bool operator==(const Utf8CharIterator& a, const Utf8CharIterator& b) noexcept
		{
			return a.cur_ == b.cur_;
		}

	private:
		constexpr std::size_t next_size() const noexcept
		{
			return detail::decodeUtf8(cur_, end_).consumed;
		}

		const char* cur_ = nullptr;
		const char* end_ = nullptr;
	};

	struct Utf8CharView
	{
		std::string_view sv;

		constexpr Utf8CharIterator begin() const noexcept { return { sv.data(), end_data() }; }
		constexpr Utf8CharIterator end() const noexcept { return { end_data(), end_data() }; }
		constexpr std::size_t size() const noexcept { return sv.size(); }

		constexpr std::size_t length() const noexcept
		{
			std::size_t count = 0;
			for (auto it = begin(); it != end(); ++it) ++count;
			return count;
		}

		constexpr bool empty() const noexcept { return sv.empty(); }

	private:
		constexpr const char* end_data() const noexcept
		{
			return sv.empty() ? sv.data() : sv.data() + sv.size();
		}
	};
}

#endif // PUMA_TYPE_UTF8_CHAR_HPP
