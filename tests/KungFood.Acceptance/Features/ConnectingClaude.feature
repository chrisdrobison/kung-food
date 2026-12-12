Feature: Connecting Claude
  A member makes an access token on the account page; an assistant that sends it to the MCP server can list the read-only tools, until the token is revoked.

  Scenario: A token made on the account page opens the MCP server and stops working when it is revoked
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Claude Code on my laptop"
    Then the token is shown once with the server address and the Claude Code command
    And asking the MCP server for its tools with the token lists 4 tools
    And asking the MCP server for its tools without a token is refused
    When I revoke the access token "Claude Code on my laptop"
    Then asking the MCP server for its tools with the token is refused
