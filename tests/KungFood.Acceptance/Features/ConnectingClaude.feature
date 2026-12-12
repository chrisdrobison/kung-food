Feature: Connecting Claude
  A member makes an access token on the account page; an assistant that sends it to the MCP server can list the read-only tools, until the token is revoked.

  Scenario: A token made on the account page opens the MCP server and stops working when it is revoked
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Claude Code on my laptop"
    Then the token is shown once with the server address and the Claude Code command
    And asking the MCP server for its tools with the token lists 5 tools
    And asking the MCP server for its tools without a token is refused
    When I revoke the access token "Claude Code on my laptop"
    Then asking the MCP server for its tools with the token is refused

  Scenario: A token made to change the shopping list adds an item that the shopping page then shows
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Shopping helper" that can change the shopping list
    Then asking the MCP server for its tools with the token lists 6 tools
    When I ask the MCP server with the token to add "oat milk" to the shopping list
    And I open my shopping list
    Then the shopping list shows "oat milk"

  Scenario: A token made to change the meal plan adds a meal that the plan page then shows
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I make an access token named "Planning helper" that can change the meal plan
    Then asking the MCP server for its tools with the token lists 6 tools
    When I ask the MCP server with the token to plan "Lentil soup" on a Wednesday of next week
    And I open my plan
    And I go to the next week of my plan
    Then "Wednesday" lists the meal "Lentil soup" for everyone
